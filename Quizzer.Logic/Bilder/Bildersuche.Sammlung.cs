using Quizzer.Logic.Ki;
using System.Text.Json;

namespace Quizzer.Logic.Bilder
{
    /// <summary>Woher ein ganzes Spiel seine Bilder bekommt: je Suchwort eines, viele auf einmal (M80). Tests stellen es nach.</summary>
    public interface IBildersammlung
    {
        /// <summary>Je Suchwort das passendste Bild; was nicht zu finden ist, fehlt.</summary>
        /// <param name="worte">Wie bei <see cref="IBildersuche.SucheAsync"/>: mehrere Schreibweisen mit <c>|</c>, die deutsche zuerst.</param>
        Task<IReadOnlyDictionary<string, Bildtreffer>> FindeAlleAsync(IReadOnlyCollection<string> worte, CancellationToken ct);

        /// <summary>Lädt, worauf <see cref="Bildtreffer.Vorschau"/> zeigt - hier schon die Fassung für den Beamer.</summary>
        Task<Bilddaten> VorschauAsync(Bildtreffer treffer, CancellationToken ct);
    }

    /// <summary>
    /// Bilder für viele Stellen mit wenigen Anfragen. Wikimedia bremst ohne Konto nach einigen Hundert Anfragen je Stunde; einzeln
    /// gesucht, käme ein ganzes Spiel darüber. Die KI nennt Artikeltitel, und nach denen lässt sich gebündelt fragen. Nur was so nicht
    /// zu finden ist, wird einzeln gesucht.
    /// </summary>
    public sealed partial class Bildersuche
    {
        /// <summary>Eine der festen Breiten von Wikimedia, für den Beamer breit genug. Mit <see cref="Vollbreite"/> wöge ein Spiel doppelt so viel.</summary>
        internal const int Sammelbreite = 1280;

        /// <summary>Die Schnittstelle erlaubt 50 Titel je Anfrage.</summary>
        private const int Buendel = 40;

        private sealed record Gesuchtes(string Worte, string Deutsch, string? Englisch);

        public async Task<IReadOnlyDictionary<string, Bildtreffer>> FindeAlleAsync(IReadOnlyCollection<string> worte, CancellationToken ct)
        {
            var gesucht = worte.Distinct().Select(Zerlege).OfType<Gesuchtes>().ToList();
            var funde = new Dictionary<string, Bildtreffer>();

            if (gesucht.Count == 0)
                return funde;

            var englisch = await TitelbilderAsync(Englisch, gesucht.Select(g => g.Englisch).OfType<string>(), ct);
            var deutsch = await TitelbilderAsync(Deutsch, gesucht.Select(g => g.Deutsch), ct);

            var einzeln = true;

            foreach (var g in gesucht)
            {
                var ausDeutsch = deutsch.GetValueOrDefault(g.Deutsch);
                var ausEnglisch = g.Englisch == null ? null : englisch.GetValueOrDefault(g.Englisch);
                var notfalls = ausDeutsch ?? ausEnglisch;
                var fund = Bildwahl.Titelbild(g.Worte, ausDeutsch, ausEnglisch);

                try
                {
                    if (fund == null && einzeln)
                        fund = notfalls == null ? await EinzelnAsync(g, ct) : await FotoAsync(g, ct);
                }
                catch (KiFehler)
                {
                    // Gebremst oder weg: was die Bündel gebracht haben, bleibt.
                    einzeln = false;
                }

                // Lieber die Lagekarte als gar kein Bild.
                if ((fund ?? notfalls) is { } bestes)
                    funde[g.Worte] = bestes;
            }

            return funde;
        }

        private static Gesuchtes? Zerlege(string worte)
            => worte.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) switch
            {
                [] => null,
                [var einziges] => new Gesuchtes(worte, einziges, null),
                [var erstes, .., var letztes] => new Gesuchtes(worte, erstes, letztes),
            };

        /// <summary>Die Volltextsuche, bis die erste Quelle etwas hat.</summary>
        private async Task<Bildtreffer?> EinzelnAsync(Gesuchtes g, CancellationToken ct)
            => (await ArtikelbilderAsync(Deutsch, g.Deutsch, ct, Sammelbreite)).FirstOrDefault()
                ?? (await ArtikelbilderAsync(Englisch, g.Englisch ?? g.Deutsch, ct, Sammelbreite)).FirstOrDefault()
                ?? await FotoAsync(g, ct);

        /// <summary>Ein Foto von Commons, wenn die Artikel keines führen.</summary>
        private async Task<Bildtreffer?> FotoAsync(Gesuchtes g, CancellationToken ct)
            => (await CommonsAsync(g.Englisch ?? g.Deutsch, ct, Sammelbreite)).FirstOrDefault(b => Bildwahl.ZeigtSache(g.Worte, b));

        /// <summary>Zu jedem Artikeltitel sein Titelbild, Weiterleitungen eingeschlossen.</summary>
        private async Task<Dictionary<string, Bildtreffer>> TitelbilderAsync(string wiki, IEnumerable<string> titel, CancellationToken ct)
        {
            var bilder = new Dictionary<string, Bildtreffer>();

            foreach (var buendel in titel.Distinct().Chunk(Buendel))
            {
                Dictionary<string, string> namen;

                using (var antwort = await FrageAsync(wiki,
                    "redirects=1&prop=pageimages&piprop=name&pilicense=any&pilimit=50&titles=" + Uri.EscapeDataString(string.Join('|', buendel)), ct))
                    namen = Dateinamen(antwort, buendel);

                if (namen.Count == 0)
                    continue;

                var dateien = await DateienAsync(wiki,
                    "titles=" + Uri.EscapeDataString(string.Join('|', namen.Values.Distinct().Select(n => "File:" + n))), Sammelbreite, MinArtikelbreite, ct);

                foreach (var (gesucht, datei) in namen)
                {
                    if (dateien.FirstOrDefault(d => Schluessel(d.Datei) == Schluessel(datei)) is { } treffer)
                        bilder[gesucht] = treffer;
                }
            }

            return bilder;
        }

        /// <summary>Von jedem gesuchten Titel über Schreibweise und Weiterleitung zur Seite und ihrem Bild.</summary>
        private static Dictionary<string, string> Dateinamen(JsonDocument antwort, IEnumerable<string> gesucht)
        {
            var weiter = Umleitungen(antwort, "normalized").Concat(Umleitungen(antwort, "redirects"))
                .GroupBy(u => u.Von).ToDictionary(g => g.Key, g => g.First().Nach);
            var jeSeite = Seiten(antwort).Select(s => (Titel: Text(s, "title"), Bild: Text(s, "pageimage")))
                .Where(s => s.Bild.Length > 0).DistinctBy(s => s.Titel).ToDictionary(s => s.Titel, s => s.Bild);
            var namen = new Dictionary<string, string>();

            foreach (var titel in gesucht)
            {
                var ziel = titel;

                // Schreibweise, Weiterleitung und deren Ziel: mehr Sprünge macht Wikipedia nicht.
                for (var sprung = 0; sprung < 3 && weiter.TryGetValue(ziel, out var naechstes); sprung++)
                    ziel = naechstes;

                if (jeSeite.TryGetValue(ziel, out var bild))
                    namen[titel] = bild;
            }

            return namen;
        }

        private static IEnumerable<(string Von, string Nach)> Umleitungen(JsonDocument antwort, string art)
            => antwort.RootElement.ValueKind == JsonValueKind.Object
                && antwort.RootElement.TryGetProperty("query", out var query) && query.TryGetProperty(art, out var liste) && liste.ValueKind == JsonValueKind.Array
                ? liste.EnumerateArray().Select(u => (Text(u, "from"), Text(u, "to")))
                : [];
    }
}
