using Quizzer.Logic.Ki;
using System.Text.Json;

namespace Quizzer.Logic.Bilder
{
    /// <summary>Ein gefundenes Bild samt dem, was seine Lizenz zu nennen verlangt.</summary>
    /// <param name="Wiki">Das Wiki, das die Datei kennt - dort wird die große Fassung erfragt.</param>
    /// <param name="Datei">Der Seitentitel der Datei, etwa <c>File:Tour Eiffel.jpg</c>.</param>
    /// <param name="NichtFrei">Filmplakat, Cover, Logo: gehört jemandem und darf nur im privaten Rahmen gezeigt werden.</param>
    public sealed record Bildtreffer(string Wiki, string Datei, Uri Vorschau, string Urheber, string Lizenz, string Seite, bool NichtFrei = false)
    {
        /// <summary>Der Dateiname ohne Namensraum und Endung, zum Lesen.</summary>
        public string Titel => Path.GetFileNameWithoutExtension(Datei[(Datei.IndexOf(':') + 1)..]).Replace('_', ' ');

        /// <summary>Die Lizenz, und bei geschützten Bildern die Warnung davor.</summary>
        public string Rechte => NichtFrei ? "urheberrechtlich geschützt, nur privat zeigen" : Lizenz;

        /// <summary>Die Quellenangabe für die Notizen der Frage.</summary>
        public string Nachweis => string.Join(", ", new[] { $"„{Titel}“", Urheber, Rechte, Seite }.Where(t => t.Length > 0));
    }

    /// <summary>Ein geladenes Bild.</summary>
    public sealed record Bilddaten(string MediaType, byte[] Inhalt);

    /// <summary>Woher der Editor seine Bilder bekommt. Tests stellen es nach.</summary>
    public interface IBildersuche
    {
        /// <param name="worte">Mehrere Schreibweisen mit <c>|</c>, die deutsche zuerst.</param>
        Task<IReadOnlyList<Bildtreffer>> SucheAsync(string worte, CancellationToken ct);

        Task<Bilddaten> VorschauAsync(Bildtreffer treffer, CancellationToken ct);

        Task<Bilddaten> LadeAsync(Bildtreffer treffer, CancellationToken ct);
    }

    /// <summary>
    /// Bilder aus Wikipedia und Wikimedia Commons (M77): ohne Schlüssel und ohne Konto. Zuerst die Titelbilder der passenden
    /// Wikipedia-Artikel - ein Mensch hat sie als das Bild zur Sache gewählt -, dann die Volltextsuche in Commons.
    /// <para>
    /// Filmplakate, Cover und Logos sind geschützt und stehen nur in der englischen Wikipedia, klein. Sie sind als
    /// <see cref="Bildtreffer.NichtFrei"/> gekennzeichnet.
    /// </para>
    /// <para>
    /// Gesucht wird vom Rechner des Spielleiters, nicht vom Server. Hinaus gehen nur die Suchworte. Verbunden wird nur mit
    /// Wikimedia, auch wenn eine Antwort anderswohin zeigt.
    /// </para>
    /// </summary>
    public sealed partial class Bildersuche : IBildersuche, IBildersammlung, IDisposable
    {
        public const int MaxTreffer = 8;
        public const int MaxBytes = 20 * 1024 * 1024;

        /// <summary>Wikimedia liefert Vorschaubilder nur in festen Breiten - diese beiden gehören dazu.</summary>
        internal const int Vorschaubreite = 330;
        internal const int Vollbreite = 1920;

        private const int MinBreite = 400;

        /// <summary>Plakate und Cover sind in der englischen Wikipedia absichtlich klein, meist 220 bis 300 Punkte breit.</summary>
        private const int MinArtikelbreite = 180;
        private const string Commons = "commons.wikimedia.org";
        private const string Deutsch = "de.wikipedia.org";
        private const string Englisch = "en.wikipedia.org";

        private static readonly string[] Bildtypen = ["image/jpeg", "image/png", "image/gif", "image/webp", "image/svg+xml"];

        private readonly HttpClient http;

        /// <summary>Wikimedia bremst ohne Konto nach einigen Hundert Anfragen je Stunde und nennt, wie lange. Länger wartet hier niemand.</summary>
        private static readonly TimeSpan MaxWartezeit = TimeSpan.FromSeconds(60);

        public Bildersuche()
            : this(new SocketsHttpHandler { AllowAutoRedirect = false, AutomaticDecompression = System.Net.DecompressionMethods.All })
        {
        }

        internal Bildersuche(HttpMessageHandler handler)
        {
            http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(20) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("Quizzer-Bildersuche/1.0");
        }

        public async Task<IReadOnlyList<Bildtreffer>> SucheAsync(string worte, CancellationToken ct)
        {
            var schreibweisen = (worte ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            if (schreibweisen.Length == 0)
                return [];

            var treffer = new List<Bildtreffer>();
            KiFehler? fehler = null;

            // Fällt eine Quelle aus, zählen die anderen.
            foreach (var quelle in new[]
            {
                () => ArtikelbilderAsync(Deutsch, schreibweisen[0], ct),
                () => ArtikelbilderAsync(Englisch, schreibweisen[^1], ct),
                () => CommonsAsync(schreibweisen[^1], ct),
            })
            {
                try
                {
                    treffer.AddRange(await quelle());
                }
                catch (KiFehler e)
                {
                    fehler = e;
                }
            }

            if (treffer.Count == 0 && fehler != null)
                throw fehler;

            // Ein geschütztes Titelbild ist das Plakat oder Cover selbst - das freie Bild daneben zeigt nur etwas Verwandtes.
            // Mit nur einer Schreibweise ist ungewiss, ob der englische Artikel dieselbe Sache meint.
            if (schreibweisen.Length > 1 && treffer.FirstOrDefault(t => t.Wiki == Englisch) is { NichtFrei: true } plakat)
            {
                treffer.Remove(plakat);
                treffer.Insert(0, plakat);
            }

            return treffer.DistinctBy(t => Schluessel(t.Datei)).Take(MaxTreffer).ToList();
        }

        public Task<Bilddaten> VorschauAsync(Bildtreffer treffer, CancellationToken ct) => HoleBildAsync(treffer.Vorschau, ct);

        public async Task<Bilddaten> LadeAsync(Bildtreffer treffer, CancellationToken ct)
        {
            var gross = (await DateienAsync(treffer.Wiki, "titles=" + Uri.EscapeDataString(treffer.Datei), Vollbreite, 0, ct)).FirstOrDefault()
                ?? throw new KiFehler("Das Bild gibt es dort nicht mehr.");

            return await HoleBildAsync(gross.Vorschau, ct);
        }

        private async Task<IEnumerable<Bildtreffer>> ArtikelbilderAsync(string wiki, string worte, CancellationToken ct, int breite = Vorschaubreite)
        {
            using var antwort = await FrageAsync(wiki,
                "prop=pageimages&piprop=name&pilicense=any&generator=search&gsrnamespace=0&gsrlimit=3&gsrsearch=" + Uri.EscapeDataString(worte), ct);

            var namen = Seiten(antwort).Select(s => Text(s, "pageimage")).Where(n => n.Length > 0).ToList();

            if (namen.Count == 0)
                return [];

            var bilder = await DateienAsync(wiki, "titles=" + Uri.EscapeDataString(string.Join('|', namen.Select(n => "File:" + n))), breite, MinArtikelbreite, ct);

            // Die zweite Antwort kommt in eigener Ordnung - die der Suche zählt.
            return namen.SelectMany(n => bilder.Where(b => Schluessel(b.Datei) == Schluessel(n)));
        }

        private async Task<IEnumerable<Bildtreffer>> CommonsAsync(string worte, CancellationToken ct, int breite = Vorschaubreite)
            => await DateienAsync(Commons,
                "generator=search&gsrnamespace=6&gsrlimit=12&gsrsearch=" + Uri.EscapeDataString("filetype:bitmap|drawing " + worte), breite, MinBreite, ct);

        /// <summary>Dateien samt Adresse in der gewünschten Breite, Urheber und Lizenz.</summary>
        private async Task<List<Bildtreffer>> DateienAsync(string wiki, string welche, int breite, int minBreite, CancellationToken ct)
        {
            using var antwort = await FrageAsync(wiki,
                $"prop=imageinfo&iiprop=url%7Csize%7Cmime%7Cextmetadata&iiextmetadatafilter=Artist%7CLicenseShortName%7CNonFree&iiurlwidth={breite}&{welche}", ct);

            var treffer = new List<Bildtreffer>();

            foreach (var seite in Seiten(antwort))
            {
                if (!seite.TryGetProperty("imageinfo", out var infos) || infos.ValueKind != JsonValueKind.Array || infos.GetArrayLength() == 0)
                    continue;

                var info = infos[0];
                var typ = Text(info, "mime");
                var zuKlein = typ != "image/svg+xml" && info.TryGetProperty("width", out var w) && w.TryGetInt32(out var px) && px < minBreite;

                if (!Bildtypen.Contains(typ) || zuKlein || !Uri.TryCreate(Text(info, "thumburl"), UriKind.Absolute, out var adresse))
                    continue;

                treffer.Add(new Bildtreffer(wiki, Text(seite, "title"), adresse, Angabe(info, "Artist"), Angabe(info, "LicenseShortName"),
                    Text(info, "descriptionurl"), NichtFrei(info)));
            }

            return treffer;
        }

        private async Task<JsonDocument> FrageAsync(string wiki, string abfrage, CancellationToken ct)
        {
            var daten = await HoleAsync(new Uri($"https://{wiki}/w/api.php?action=query&format=json&formatversion=2&{abfrage}"), ct);

            try
            {
                return JsonDocument.Parse(daten.Inhalt);
            }
            catch (JsonException)
            {
                throw new KiFehler($"{wiki} hat unverständlich geantwortet.");
            }
        }

        private async Task<Bilddaten> HoleBildAsync(Uri adresse, CancellationToken ct)
        {
            var daten = await HoleAsync(adresse, ct);

            return daten.MediaType.StartsWith("image/", StringComparison.Ordinal) && daten.MediaType != "image/svg+xml"
                ? daten
                : throw new KiFehler("Wikimedia hat statt eines Bildes etwas anderes geschickt.");
        }

        private async Task<Bilddaten> HoleAsync(Uri adresse, CancellationToken ct)
        {
            if (!IstWikimedia(adresse))
                throw new KiFehler($"{adresse.Host} gehört nicht zu Wikimedia.");

            try
            {
                using var antwort = await HoleMitGeduldAsync(adresse, ct);

                if (antwort.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
                    throw new KiFehler("Wikimedia nimmt gerade keine weiteren Anfragen an. Bitte in einer Minute noch einmal suchen.");

                if (!antwort.IsSuccessStatusCode)
                    throw new KiFehler($"{adresse.Host} antwortet mit {(int)antwort.StatusCode}.");

                await using var strom = await antwort.Content.ReadAsStreamAsync(ct);
                using var puffer = new MemoryStream();
                var block = new byte[64 * 1024];
                int gelesen;

                while ((gelesen = await strom.ReadAsync(block, ct)) > 0)
                {
                    if (puffer.Length + gelesen > MaxBytes)
                        throw new KiFehler("Das Bild ist größer als 20 MB.");

                    puffer.Write(block, 0, gelesen);
                }

                return new Bilddaten(antwort.Content.Headers.ContentType?.MediaType ?? string.Empty, puffer.ToArray());
            }
            catch (Exception e) when (e is HttpRequestException or IOException)
            {
                throw new KiFehler($"{adresse.Host} ist nicht erreichbar.");
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                throw new KiFehler($"{adresse.Host} hat nicht rechtzeitig geantwortet.");
            }
        }

        /// <summary>Wie oft eine Anfrage wartet, wenn Wikimedia bremst. Vor dem Editor sitzt jemand, ein ganzes Spiel darf länger dauern.</summary>
        public int Geduld { get; init; } = 1;

        /// <summary>
        /// Wikimedia nennt oft „0" oder „1 Sekunde" und bremst danach weiter (gemessen, M80). Gewartet wird deshalb mindestens so lange,
        /// mit jedem Versuch das Doppelte.
        /// </summary>
        internal TimeSpan Mindestpause { get; init; } = TimeSpan.FromSeconds(1);

        /// <summary>Wartet, wenn Wikimedia bremst - sonst blieben bei vielen Stellen die letzten ohne Bild.</summary>
        private async Task<HttpResponseMessage> HoleMitGeduldAsync(Uri adresse, CancellationToken ct)
        {
            for (var versuch = 0; ; versuch++)
            {
                var antwort = await http.GetAsync(adresse, HttpCompletionOption.ResponseHeadersRead, ct);

                var pause = antwort.Headers.RetryAfter?.Delta ?? TimeSpan.Zero;

                if (pause < Mindestpause * (1 << versuch))
                    pause = Mindestpause * (1 << versuch);

                if (versuch >= Geduld || antwort.StatusCode != System.Net.HttpStatusCode.TooManyRequests || pause > MaxWartezeit)
                    return antwort;

                antwort.Dispose();
                await Task.Delay(pause, ct);
            }
        }

        internal static bool IstWikimedia(Uri adresse)
            => adresse.Scheme == Uri.UriSchemeHttps
                && (adresse.Host.EndsWith(".wikimedia.org", StringComparison.OrdinalIgnoreCase)
                    || adresse.Host.EndsWith(".wikipedia.org", StringComparison.OrdinalIgnoreCase));

        /// <summary>Die Seiten der Antwort in der Ordnung der Suche - die Antwort selbst ordnet nach Seitennummer.</summary>
        private static IEnumerable<JsonElement> Seiten(JsonDocument antwort)
            => antwort.RootElement.ValueKind == JsonValueKind.Object
                && antwort.RootElement.TryGetProperty("query", out var query) && query.TryGetProperty("pages", out var seiten) && seiten.ValueKind == JsonValueKind.Array
                ? seiten.EnumerateArray().OrderBy(s => s.TryGetProperty("index", out var i) && i.TryGetInt32(out var n) ? n : int.MaxValue)
                : [];

        private static string Text(JsonElement e, string name)
            => e.TryGetProperty(name, out var wert) && wert.ValueKind == JsonValueKind.String ? wert.GetString()! : string.Empty;

        /// <summary>Eine Angabe aus <c>extmetadata</c>; der Urheber kommt als HTML.</summary>
        private static string Angabe(JsonElement info, string name)
        {
            if (!info.TryGetProperty("extmetadata", out var angaben) || angaben.ValueKind != JsonValueKind.Object || !angaben.TryGetProperty(name, out var angabe))
                return string.Empty;

            var text = LinkAbruf.HtmlZuText(Text(angabe, "value")).ReplaceLineEndings(" ").Trim();
            return text.Length <= 100 ? text : text[..100].TrimEnd() + " …";
        }

        /// <summary>Der Wert kommt je nach Wiki als Text, Zahl oder Wahrheitswert; fehlt er, ist das Bild frei.</summary>
        private static bool NichtFrei(JsonElement info)
            => info.TryGetProperty("extmetadata", out var angaben) && angaben.ValueKind == JsonValueKind.Object
                && angaben.TryGetProperty("NonFree", out var angabe) && angabe.TryGetProperty("value", out var wert)
                && wert.ToString().ToLowerInvariant() is not ("" or "0" or "false");

        private static string Schluessel(string datei) => datei[(datei.IndexOf(':') + 1)..].Replace('_', ' ').ToUpperInvariant();

        public void Dispose() => http.Dispose();
    }
}
