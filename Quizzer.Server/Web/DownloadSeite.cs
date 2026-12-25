using Microsoft.IdentityModel.JsonWebTokens;
using Quizzer.DataModels.Transfer.Server;
using Quizzer.Server.Infrastructure;
using Quizzer.Server.Updates;
using System.Globalization;
using System.Security.Claims;

namespace Quizzer.Server.Web
{
    /// <summary>
    /// Das Programm herunterladen, nach der Anmeldung (M52). Dasselbe Paket wie die Selbstaktualisierung
    /// (<see cref="ClientPackageEndpoints"/>); deren Weg bleibt ohne Anmeldung, weil ein als zu alt
    /// abgewiesenes WPF ihn braucht.
    /// </summary>
    public static class DownloadSeite
    {
        public const string Pfad = "/download";

        public const string PaketPfad = "/download/paket";

        /// <summary>SQL Server 2022 Express, Installationsprogramm von Microsoft (Seite "SQL Server Express LocalDB" auf Microsoft Learn).</summary>
        private const string LocalDbLink = "https://go.microsoft.com/fwlink/?linkid=2215160";

        private static readonly CultureInfo Deutsch = CultureInfo.GetCultureInfo("de-AT");

        public static void Map(WebApplication app)
        {
            app.MapGet(Pfad, async (HttpContext http, ClientPackageStore store, CancellationToken ct) =>
                    WebSeite.Ergebnis("Quizzer herunterladen", Rumpf(await store.InfoAsync(ct), http.Request.Host.Value),
                        http.User.FindFirstValue(JwtRegisteredClaimNames.Name)))
                .RequireAuthorization(WebAnmeldung.Richtlinie);

            app.MapGet(PaketPfad, (ClientPackageStore store) =>
                    store.Find() is { } paket
                        ? Results.File(paket.FullPath, "application/zip", ClientPackageStore.FileName(paket.Version), enableRangeProcessing: true)
                        : Results.Redirect(Pfad))
                .RequireAuthorization(WebAnmeldung.Richtlinie)
                .RequireRateLimiting(ServerSetup.AuthRateLimit);
        }

        private static string Rumpf(ClientPackageInfo? info, string? host)
        {
            if (info == null || PackageVersion.TryParseExact(info.Version) is not { } version)
                return """<p class="hinweis">Zurzeit liegt kein Programm zum Herunterladen bereit. Bitte sag dem Spielleiter Bescheid.</p>""";

            var groesse = Math.Max(1, Math.Round(info.Size / 1_000_000d)).ToString("N0", Deutsch);

            return $"""
                <p>Das Programm für Windows, um Spiele vorzubereiten und zu leiten. Zum Mitspielen brauchst du es
                nicht, dafür genügt der Browser am Handy.</p>
                <p><a class="knopf" href="{PaketPfad}">Herunterladen</a></p>
                <p class="zusatz">Stand {version.Stamp.ToString("d. MMMM yyyy", Deutsch)}, ZIP-Datei mit {groesse} MB</p>

                <h2>Installieren</h2>
                <ol>
                  <li><strong>SQL Server LocalDB installieren.</strong> Quizzer speichert darin seine Daten. Lade das
                    <a href="{LocalDbLink}" rel="noreferrer">Installationsprogramm von Microsoft</a>, wähle darin
                    „Medien herunterladen“ und dann „LocalDB“. Führe die geladene Datei danach aus.</li>
                  <li><strong>ZIP-Datei entpacken.</strong> Klicke sie mit der rechten Maustaste an und wähle „Alle
                    extrahieren“.</li>
                  <li><strong>Quizzer.exe starten.</strong> Windows warnt beim ersten Mal, weil das Programm nicht signiert
                    ist. Klicke auf „Weitere Informationen“ und dann auf „Trotzdem ausführen“.</li>
                  <li><strong>Anmelden.</strong> Nimm dasselbe Konto wie hier. Fehlt die Serveradresse, trag sie unter
                    „Einstellungen“ bei „Server“ ein: <code>https://{WebSeite.Text(host)}</code></li>
                </ol>
                <p>Neue Versionen bietet das Programm später im Anmeldefenster selbst an.</p>

                <details>
                  <summary>Prüfsumme</summary>
                  <p>Version {WebSeite.Text(info.Version)}, SHA-256:</p>
                  <p><code>{WebSeite.Text(info.Sha256)}</code></p>
                </details>
                """;
        }
    }
}
