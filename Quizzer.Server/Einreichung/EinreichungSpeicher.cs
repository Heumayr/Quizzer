using Microsoft.Extensions.Options;
using Quizzer.DataModels.Transfer.Einreichung;
using Quizzer.Server.Infrastructure;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Quizzer.Server.Einreichung
{
    /// <summary>
    /// Einladungslinks und wartende Einreichungen als Dateien im Ordner <c>.einreichungen</c> des Medien-Volumes
    /// (M51, Nr. 14) - wie <c>KiSpeicher</c>: kein Abgleich, keine Migration, in derselben Sicherung. Vor der
    /// Freigabe ist eine Einreichung keine Frage und darf in keiner Tabelle stehen, die abgeglichen wird.
    /// </summary>
    public sealed class EinreichungSpeicher(IOptions<ServerOptions> options, TimeProvider zeit)
    {
        /// <summary>Ein Link, wie er in <c>links.json</c> steht.</summary>
        public sealed class Link
        {
            public Guid Id { get; set; }
            public Guid Konto { get; set; }
            public string Name { get; set; } = string.Empty;
            public string Code { get; set; } = string.Empty;
            public DateTimeOffset ErstelltAm { get; set; }
            public DateTimeOffset GueltigBis { get; set; }
        }

        public enum Ablage
        {
            Angenommen,
            LinkUngueltig,
            Voll,
        }

        private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

        private readonly SemaphoreSlim gate = new(1, 1);

        public string Ordner { get; } = Path.Combine(options.Value.MediaRoot, ".einreichungen");

        private string LinksPfad => Path.Combine(Ordner, "links.json");

        public Task<EinreichungenUebersicht> UebersichtAsync(Guid konto, CancellationToken ct) => ImGateAsync(async () =>
        {
            var links = await LiesLinksAsync(ct);
            var eigene = links.Where(l => l.Konto == konto).ToList();
            var einreichungen = new List<EinreichungDto>();

            foreach (var link in eigene)
                foreach (var datei in Dateien(link.Id))
                    if (await LiesAsync<EinreichungDto>(datei, ct) is { } einreichung)
                        einreichungen.Add(einreichung);

            return new EinreichungenUebersicht(
                eigene.Where(IstGueltig)
                    .OrderBy(l => l.ErstelltAm)
                    .Select(l => Dto(l, einreichungen.Count(e => e.LinkId == l.Id)))
                    .ToList(),
                einreichungen.OrderBy(e => e.EingereichtAm).ToList());
        }, ct);

        public Task<(string? Fehler, EinreichLinkDto? Link)> NeuerLinkAsync(Guid konto, NeuerEinreichLink neu, CancellationToken ct)
            => ImGateAsync<(string?, EinreichLinkDto?)>(async () =>
            {
                var name = neu.Name?.Trim() ?? string.Empty;

                if (name.Length is 0 or > EinreichGrenzen.MaxLinkName)
                    return ($"Bitte einen Namen mit höchstens {EinreichGrenzen.MaxLinkName} Zeichen angeben, etwa „Silvesterquiz“.", null);

                if (neu.GueltigTage is < 1 or > EinreichGrenzen.MaxGueltigTage)
                    return ($"Ein Link gilt zwischen 1 und {EinreichGrenzen.MaxGueltigTage} Tagen.", null);

                var links = await LiesLinksAsync(ct);
                if (links.Count(l => l.Konto == konto && IstGueltig(l)) >= EinreichGrenzen.MaxLinksJeKonto)
                    return ($"Es gibt schon {EinreichGrenzen.MaxLinksJeKonto} aktive Links. Bitte zuerst einen beenden.", null);

                var jetzt = zeit.GetUtcNow();
                var link = new Link
                {
                    Id = Guid.NewGuid(),
                    Konto = konto,
                    Name = name,
                    Code = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16)),
                    ErstelltAm = jetzt,
                    GueltigBis = jetzt.AddDays(neu.GueltigTage),
                };

                // Abgelaufene ohne wartende Einreichung braucht niemand mehr.
                links.RemoveAll(l => !IstGueltig(l) && !Dateien(l.Id).Any());
                links.Add(link);
                await SchreibAsync(LinksPfad, links, ct);

                return (null, Dto(link, 0));
            }, ct);

        /// <summary>Beendet den Link sofort. Was schon eingereicht ist, wartet weiter auf die Freigabe.</summary>
        public Task<bool> BeendeLinkAsync(Guid konto, Guid linkId, CancellationToken ct) => ImGateAsync(async () =>
        {
            var links = await LiesLinksAsync(ct);
            if (links.FirstOrDefault(l => l.Id == linkId && l.Konto == konto) is not { } link)
                return false;

            if (IstGueltig(link))
                link.GueltigBis = zeit.GetUtcNow();

            await SchreibAsync(LinksPfad, links, ct);
            return true;
        }, ct);

        /// <summary>Der gültige Link zu einem Code - <c>null</c> für unbekannt, abgelaufen und beendet gleichermaßen.</summary>
        public Task<Link?> FindeAsync(string code, CancellationToken ct)
            => ImGateAsync(async () => Suche(await LiesLinksAsync(ct), code), ct);

        /// <summary>
        /// Legt eine Einreichung ab. Die Id entsteht aus Link und Inhalt: ein doppelt abgeschicktes Formular ergibt
        /// dieselbe Datei, nicht zwei Einreichungen.
        /// </summary>
        public Task<Ablage> LegeAbAsync(string code, EinreichungDto einreichung, byte[]? bild, CancellationToken ct) => ImGateAsync(async () =>
        {
            // Noch einmal unter dem Schloss: zwischen Aufruf der Seite und Absenden kann der Link enden.
            if (Suche(await LiesLinksAsync(ct), code) is not { } link)
                return Ablage.LinkUngueltig;

            einreichung.LinkId = link.Id;
            einreichung.LinkName = link.Name;
            einreichung.Id = InhaltsId(link.Id, einreichung, bild);
            einreichung.EingereichtAm = zeit.GetUtcNow();

            var pfad = JsonPfad(link.Id, einreichung.Id);
            if (File.Exists(pfad))
                return Ablage.Angenommen;

            if (!HatPlatz(link.Id, bild?.LongLength ?? 0))
                return Ablage.Voll;

            Directory.CreateDirectory(LinkOrdner(link.Id));

            // Erst das Bild: eine Einreichung, die auf ein fehlendes Bild zeigt, darf nie sichtbar werden.
            if (bild != null)
                await SchreibBytesAsync(BildPfad(link.Id, einreichung.Id), bild, ct);

            await SchreibAsync(pfad, einreichung, ct);
            return Ablage.Angenommen;
        }, ct);

        /// <summary>Das Bild einer eigenen Einreichung - <c>null</c> auch dann, wenn sie einem anderen Konto gehört.</summary>
        public Task<(byte[] Inhalt, string Typ)?> BildAsync(Guid konto, Guid id, CancellationToken ct) => ImGateAsync<(byte[], string)?>(async () =>
        {
            if (await EigenerLinkAsync(konto, id, ct) is not { } link
                || await LiesAsync<EinreichungDto>(JsonPfad(link, id), ct) is not { BildTyp: { } typ }
                || !File.Exists(BildPfad(link, id)))
                return null;

            return (await File.ReadAllBytesAsync(BildPfad(link, id), ct), typ);
        }, ct);

        public Task<bool> LoescheAsync(Guid konto, Guid id, CancellationToken ct) => ImGateAsync(async () =>
        {
            if (await EigenerLinkAsync(konto, id, ct) is not { } link)
                return false;

            File.Delete(JsonPfad(link, id));
            File.Delete(BildPfad(link, id));
            return true;
        }, ct);

        /// <summary>Alle Links und Einreichungen aller Konten entfernen - nur beim Zuruecksetzen des Servers (M68).</summary>
        public Task LeereAsync(CancellationToken ct) => ImGateAsync(() =>
        {
            if (Directory.Exists(Ordner))
                Directory.Delete(Ordner, recursive: true);

            return Task.FromResult(true);
        }, ct);

        private async Task<Guid?> EigenerLinkAsync(Guid konto, Guid id, CancellationToken ct)
        {
            foreach (var link in (await LiesLinksAsync(ct)).Where(l => l.Konto == konto))
                if (File.Exists(JsonPfad(link.Id, id)))
                    return link.Id;

            return null;
        }

        private Link? Suche(List<Link> links, string code)
        {
            var gesucht = Encoding.UTF8.GetBytes(code);
            return links.FirstOrDefault(l => CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(l.Code), gesucht) && IstGueltig(l));
        }

        private bool IstGueltig(Link link) => link.GueltigBis > zeit.GetUtcNow();

        private bool HatPlatz(Guid linkId, long dazu)
        {
            if (Dateien(linkId).Count() >= EinreichGrenzen.MaxOffenJeLink)
                return false;

            var alle = new DirectoryInfo(Ordner).EnumerateFiles("*", SearchOption.AllDirectories).ToList();
            return alle.Count(f => f.Extension == ".json" && f.Directory!.FullName != new DirectoryInfo(Ordner).FullName) < EinreichGrenzen.MaxOffenGesamt
                && alle.Sum(f => f.Length) + dazu <= EinreichGrenzen.MaxAblageBytes;
        }

        private static Guid InhaltsId(Guid linkId, EinreichungDto einreichung, byte[]? bild)
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            hash.AppendData(linkId.ToByteArray());
            hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(new { einreichung.Von, einreichung.Entwurf }));
            hash.AppendData(bild ?? []);
            return new Guid(hash.GetHashAndReset().AsSpan(0, 16));
        }

        private static EinreichLinkDto Dto(Link l, int offen) => new(l.Id, l.Name, l.Code, l.ErstelltAm, l.GueltigBis, offen);

        private string LinkOrdner(Guid link) => Path.Combine(Ordner, link.ToString("N"));

        private string JsonPfad(Guid link, Guid id) => Path.Combine(LinkOrdner(link), id.ToString("N") + ".json");

        private string BildPfad(Guid link, Guid id) => Path.Combine(LinkOrdner(link), id.ToString("N") + ".bild");

        private IEnumerable<string> Dateien(Guid link)
            => Directory.Exists(LinkOrdner(link)) ? Directory.EnumerateFiles(LinkOrdner(link), "*.json") : [];

        private async Task<List<Link>> LiesLinksAsync(CancellationToken ct) => await LiesAsync<List<Link>>(LinksPfad, ct) ?? [];

        private async Task<T> ImGateAsync<T>(Func<Task<T>> arbeit, CancellationToken ct)
        {
            await gate.WaitAsync(ct);
            try
            {
                return await arbeit();
            }
            finally
            {
                gate.Release();
            }
        }

        private static async Task<T?> LiesAsync<T>(string pfad, CancellationToken ct) where T : class
        {
            if (!File.Exists(pfad))
                return null;

            await using var datei = File.OpenRead(pfad);
            return await JsonSerializer.DeserializeAsync<T>(datei, Json, ct);
        }

        private Task SchreibAsync<T>(string pfad, T wert, CancellationToken ct)
            => SchreibBytesAsync(pfad, JsonSerializer.SerializeToUtf8Bytes(wert, Json), ct);

        private async Task SchreibBytesAsync(string pfad, byte[] inhalt, CancellationToken ct)
        {
            Directory.CreateDirectory(Ordner);
            var temp = pfad + ".tmp";
            await File.WriteAllBytesAsync(temp, inhalt, ct);

            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(temp, UnixFileMode.UserRead | UnixFileMode.UserWrite);

            File.Move(temp, pfad, overwrite: true);
        }
    }
}
