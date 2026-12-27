using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Logic.Ki;
using Quizzer.Server.Auth;

namespace Quizzer.Server.Ki
{
    /// <summary>
    /// Fragenentwürfe per KI (M31, 2026-10-23): prüft Freigabe und Tageslimit, holt die Links,
    /// fragt das Modell und gibt die Entwürfe zurück. <b>Gespeichert wird am Server nichts</b> -
    /// der Entwurf geht an den Editor des Anfragenden, und erst dort entsteht eine Frage.
    /// </summary>
    public sealed class KiDienst(KiSpeicher speicher, IKiModellFabrik fabrik, Func<LinkAbruf> linkAbruf, ILogger<KiDienst> log)
    {
        public sealed record Ergebnis<T>(T? Antwort, string? Fehler, int Status) where T : class;

        public async Task<KiStatusDto> StatusAsync(CurrentAccount konto, CancellationToken ct)
        {
            var k = await speicher.LadeAsync(ct);
            var (frei, grund) = Freigabe(k, konto);
            var verbleibend = Math.Max(0, k.Tageslimit - await speicher.VerbrauchtAsync(konto.AccountId, ct));

            if (frei && verbleibend == 0)
                (frei, grund) = (false, "Das Tageslimit für KI-Entwürfe ist erreicht.");

            var beschreibung = k.Anbieter == KiAnbieter.Aus ? string.Empty : $"{k.Anbieter}: {k.Modell}";
            return new KiStatusDto(frei, grund, verbleibend, k.LinksAbrufen, beschreibung);
        }

        private static (bool, string) Freigabe(KiSpeicher.Konfiguration k, CurrentAccount konto)
        {
            if (k.Anbieter == KiAnbieter.Aus)
                return (false, "Am Server ist keine KI eingerichtet (Admin: Einstellungen → KI).");

            if (k.SchluesselUnlesbar)
                return (false, "Der API-Schlüssel ist nicht mehr lesbar (Signierschlüssel des Servers gewechselt). Der Admin muss ihn neu eingeben.");

            if (k.Anbieter == KiAnbieter.Claude && k.Schluessel == null)
                return (false, "Für Claude ist kein API-Schlüssel hinterlegt.");

            if (!konto.IsAdmin && !k.Freigegeben.Contains(konto.AccountId))
                return (false, "Dein Konto ist für KI-Entwürfe nicht freigeschaltet. Der Admin kann das unter „Konten verwalten“ tun.");

            return (true, string.Empty);
        }

        public Task<Ergebnis<KiEntwurfAntwort>> EntwurfAsync(CurrentAccount konto, KiEntwurfAnfrage anfrage, CancellationToken ct)
            => FrageAsync(konto, KiAblauf.Pruefe(anfrage), async (k, verbleibend) =>
            {
                var antwort = await KiAblauf.ErzeugeAsync(anfrage, () => fabrik.Erzeuge(k), k.LinksAbrufen ? linkAbruf : null, ct);
                antwort.VerbleibendHeute = verbleibend;

                log.LogInformation("KI-Entwurf: Konto {Konto}, {Anzahl} Entwürfe, Anbieter {Anbieter}", konto.AccountId, antwort.Entwuerfe.Count, k.Anbieter);
                return antwort;
            }, ct);

        /// <summary>Prüfen, überarbeiten, Themen (M81) - mit derselben Freigabe und auf dasselbe Tageslimit wie ein Entwurf.</summary>
        public Task<Ergebnis<KiHilfeAntwort>> HilfeAsync(CurrentAccount konto, KiHilfeAnfrage anfrage, CancellationToken ct)
            => FrageAsync(konto, KiHilfeAblauf.Pruefe(anfrage), async (k, verbleibend) =>
            {
                var antwort = await KiHilfeAblauf.ErzeugeAsync(anfrage, () => fabrik.Erzeuge(k), ct);
                antwort.VerbleibendHeute = verbleibend;

                log.LogInformation("KI-Hilfe {Art}: Konto {Konto}, Anbieter {Anbieter}", anfrage.Art, konto.AccountId, k.Anbieter);
                return antwort;
            }, ct);

        private async Task<Ergebnis<T>> FrageAsync<T>(
            CurrentAccount konto, string? ungueltig, Func<KiSpeicher.Konfiguration, int, Task<T>> frage, CancellationToken ct) where T : class
        {
            if (ungueltig != null)
                return new Ergebnis<T>(null, ungueltig, StatusCodes.Status400BadRequest);

            var k = await speicher.LadeAsync(ct);
            var (frei, grund) = Freigabe(k, konto);

            if (!frei)
                return new Ergebnis<T>(null, grund, StatusCodes.Status403Forbidden);

            if (await speicher.ZaehleAsync(konto.AccountId, k.Tageslimit, ct) is not { } verbleibend)
                return new Ergebnis<T>(null, "Das Tageslimit für KI-Entwürfe ist erreicht.", StatusCodes.Status429TooManyRequests);

            try
            {
                return new Ergebnis<T>(await frage(k, verbleibend), null, StatusCodes.Status200OK);
            }
            catch (KiFehler e)
            {
                if (e.Erstatten)
                    await speicher.ErstatteAsync(konto.AccountId, CancellationToken.None);

                log.LogWarning("KI-Anfrage gescheitert: {Grund}", e.Message);
                return new Ergebnis<T>(null, e.Message, StatusCodes.Status502BadGateway);
            }
        }

        /// <summary>Für den Admin: ein kleiner Aufruf, ob Anbieter, Modell und Schlüssel passen.</summary>
        public async Task<string?> ProbeAsync(CancellationToken ct)
        {
            var k = await speicher.LadeAsync(ct);

            if (k.Anbieter == KiAnbieter.Aus)
                return "Es ist keine KI eingerichtet.";

            try
            {
                return await KiAblauf.ProbeAsync(fabrik.Erzeuge(k), ct);
            }
            catch (KiFehler e)
            {
                return e.Message;
            }
        }
    }
}
