using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Transfer.Ki;

namespace Quizzer.Logic.Ki
{
    /// <summary>Ein Modell, das zu einem Auftrag JSON im Schema liefert.</summary>
    public interface IKiModell
    {
        Task<string> ErzeugeAsync(KiAuftrag auftrag, CancellationToken ct);
    }

    /// <summary>
    /// Der Weg von der Anfrage zu den Entwürfen - derselbe am Server (<c>KiDienst</c>) und auf dem Rechner selbst
    /// (M71, Claude Code). Freigabe und Tageslimit gehören dem Server und stehen dort.
    /// </summary>
    public static class KiAblauf
    {
        private static readonly string[] Bildtypen = ["image/png", "image/jpeg", "image/gif", "image/webp"];

        /// <param name="modell">Erst nach dem Linkabruf aufgerufen; darf <see cref="KiFehler"/> werfen.</param>
        /// <param name="linkAbruf"><c>null</c>: Links werden nicht abgerufen, die Antwort sagt es.</param>
        public static async Task<KiEntwurfAntwort> ErzeugeAsync(
            KiEntwurfAnfrage anfrage, Func<IKiModell> modell, Func<LinkAbruf>? linkAbruf, CancellationToken ct)
        {
            var hinweise = new List<string>();
            var quellen = new List<LinkAbruf.Ergebnis>();

            if (anfrage.Links.Count > 0)
            {
                if (linkAbruf == null)
                {
                    hinweise.Add("Links werden auf diesem Server nicht abgerufen - Inhalt bitte als Text einfügen.");
                }
                else
                {
                    using var abruf = linkAbruf();
                    foreach (var link in anfrage.Links.Where(l => !string.IsNullOrWhiteSpace(l)))
                    {
                        var q = await abruf.HoleAsync(link, ct);
                        quellen.Add(q);

                        if (q.Fehler != null)
                            hinweise.Add($"{link}: nicht gelesen ({q.Fehler}).");
                    }
                }
            }

            var antwort = KiAuftragsbau.Lies(await modell().ErzeugeAsync(Auftrag(anfrage, quellen), ct));
            var entwuerfe = antwort.Entwuerfe.Take(anfrage.Anzahl).ToList();

            if (anfrage.Typ is { } typ && entwuerfe.Any(e => e.Typ != typ))
                hinweise.Add($"Die KI hat teils einen anderen Fragetyp gewählt als {typ}.");

            // Ein Bildverweis auf ein Bild, das es nicht gibt, fiele erst im Editor auf.
            foreach (var e in entwuerfe.Where(e => e.BildIndex is { } i && (i < 0 || i >= anfrage.Bilder.Count)))
                e.BildIndex = null;

            // Wer keine Bilder sucht, bekäme sonst etwa eine Aufdeckfrage, deren Bild niemand holt.
            if (!anfrage.BilderSuchen)
            {
                foreach (var e in entwuerfe)
                {
                    e.Bildsuche = e.Loesungsbild = null;
                    e.Zeilen.ForEach(z => z.Bildsuche = null);
                }
            }

            return new KiEntwurfAntwort
            {
                Entwuerfe = entwuerfe,
                Hinweise = [.. hinweise, .. antwort.Hinweise.Where(h => !string.IsNullOrWhiteSpace(h)).Take(10)],
            };
        }

        /// <summary>Ein kleiner Aufruf, ob das Modell antwortet: <c>null</c> heißt ja, sonst der Grund.</summary>
        public static async Task<string?> ProbeAsync(IKiModell modell, CancellationToken ct)
        {
            var anfrage = new KiEntwurfAnfrage { Thema = "Hauptstädte Europas", Anzahl = 1, Typ = QuestionType.MultipleChoice };
            var json = await modell.ErzeugeAsync(Auftrag(anfrage, []), ct);
            return KiAuftragsbau.Lies(json).Entwuerfe.Count > 0 ? null : "Die KI hat geantwortet, aber keinen Entwurf geliefert.";
        }

        private static KiAuftrag Auftrag(KiEntwurfAnfrage anfrage, IReadOnlyList<LinkAbruf.Ergebnis> quellen)
            => new(KiAuftragsbau.System, KiAuftragsbau.Nutzer(anfrage, quellen), anfrage.Bilder, KiAuftragsbau.Schema());

        /// <summary>Was an der Anfrage nicht geht; <c>null</c>, wenn alles passt.</summary>
        public static string? Pruefe(KiEntwurfAnfrage a)
        {
            if (string.IsNullOrWhiteSpace(a.Thema) && string.IsNullOrWhiteSpace(a.Text) && a.Links.Count == 0 && a.Bilder.Count == 0)
                return "Bitte ein Thema, Text, Links oder Bilder angeben.";

            if (a.Anzahl is < 1 or > KiEntwurfAnfrage.MaxAnzahl)
                return $"Es gehen 1 bis {KiEntwurfAnfrage.MaxAnzahl} Entwürfe auf einmal.";

            if (a.Links.Count > KiEntwurfAnfrage.MaxLinks)
                return $"Höchstens {KiEntwurfAnfrage.MaxLinks} Links.";

            if (a.Bilder.Count > KiEntwurfAnfrage.MaxBilder)
                return $"Höchstens {KiEntwurfAnfrage.MaxBilder} Bilder.";

            if ((a.Text?.Length ?? 0) > KiEntwurfAnfrage.MaxTextZeichen || (a.Thema?.Length ?? 0) > (a.AusNotizen ? KiEntwurfAnfrage.MaxNotizen : 500) || (a.Wuensche?.Length ?? 0) > 1000)
                return "Der Text ist zu lang.";

            if (a.Kategorien.Count > KiEntwurfAnfrage.MaxKategorien || a.Kategorien.Append(a.Vorauswahl).Any(k => k?.Length > 200))
                return "Zu viele oder zu lange Kategorien.";

            if (a.Spielfeld is { } feld && Pruefe(feld, a.Anzahl) is { } falsch)
                return falsch;

            foreach (var bild in a.Bilder)
            {
                if (!Bildtypen.Contains(bild.MediaType))
                    return $"„{bild.Name}“: nur PNG, JPEG, GIF oder WebP.";

                if (bild.Base64.Length > KiEntwurfAnfrage.MaxBildBytes / 3 * 4 + 4)
                    return $"„{bild.Name}“ ist größer als 5 MB.";

                if (!Convert.TryFromBase64String(bild.Base64, new byte[bild.Base64.Length], out _))
                    return $"„{bild.Name}“ ist kein gültiges Bild.";
            }

            return null;
        }

        private static string? Pruefe(KiSpielfeld feld, int anzahl)
        {
            if (feld.Reihen.Count != anzahl)
                return "Je Entwurf braucht es genau eine Reihe.";

            return feld.AndereThemen.Count > KiSpielfeld.MaxAndereThemen || feld.Vorhanden.Count > KiSpielfeld.MaxVorhanden
                || feld.Typen.Count > QuestionTypeProfiles.All.Count || feld.AndereThemen.Concat(feld.Vorhanden).Any(t => t?.Length > KiSpielfeld.MaxZeichen)
                ? "Die Angaben zum Spielfeld sind zu lang."
                : null;
        }
    }
}
