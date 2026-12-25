using Quizzer.Client;
using Quizzer.DataModels;
using System.IO;
using System.Text.Json;

namespace Quizzer.Server
{
    /// <summary>
    /// Was ein Paket mitbringt: <c>server-vorgabe.json</c> neben Quizzer.exe, geschrieben von
    /// <c>wpf-paket.ps1 -ServerUrl</c>. Die Serveradresse (M38) - so startet ein weitergegebenes Paket gleich
    /// im Servermodus, und die Domain steht trotzdem nicht im Repo (F-M36-01) - und, wenn Cloudflare Access
    /// davor liegt, der Zugangsschlüssel dafür (M56).
    /// </summary>
    public static class ServerPreset
    {
        public const string FileName = "server-vorgabe.json";

        /// <summary>Wo die Datei gesucht wird (der Programmordner); Tests setzen einen eigenen.</summary>
        internal static string Folder { get; set; } = AppContext.BaseDirectory;

        private sealed record Inhalt(string? ServerUrl, string? AccessClientId = null, string? AccessClientSecret = null);

        /// <summary>
        /// Übernimmt die Vorgabe in die Einstellungen, solange dort keine Serveradresse steht - eine
        /// eingetragene gewinnt immer, auch eine abgeschaltete. Gibt zurück, ob geschrieben wurde.
        /// </summary>
        public static bool ApplyIfUnset()
        {
            var url = Read()?.ServerUrl;
            if (url == null || !string.IsNullOrWhiteSpace(UserSettings.Load().ServerUrl))
                return false;

            UserSettings.SaveServer(true, url, null, null);
            return true;
        }

        /// <summary>
        /// Der Zugangsschlüssel aus dem Paket - nur für den Server, den das Paket nennt. Jede andere Adresse
        /// bekäme sonst ein Geheimnis, das nicht für sie gedacht ist.
        /// </summary>
        public static AccessServiceToken? ServiceTokenFor(Uri server)
        {
            if (Read() is not { ServerUrl: { } eigene } vorgabe)
                return null;

            var gleicherServer = Uri.Compare(ServerSession.NormalizeUrl(eigene), server,
                UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) == 0;
            return gleicherServer ? AccessServiceToken.From(vorgabe.AccessClientId, vorgabe.AccessClientSecret) : null;
        }

        /// <summary>Die Vorgabe mit geprüfter Adresse, oder <c>null</c>, wenn es keine brauchbare gibt.</summary>
        private static Inhalt? Read()
        {
            var pfad = Path.Combine(Folder, FileName);
            if (!File.Exists(pfad))
                return null;

            try
            {
                var inhalt = JsonSerializer.Deserialize<Inhalt>(File.ReadAllText(pfad));
                if (inhalt is null || string.IsNullOrWhiteSpace(inhalt.ServerUrl))
                    return null;

                ServerSession.NormalizeUrl(inhalt.ServerUrl);
                return inhalt with { ServerUrl = inhalt.ServerUrl.Trim() };
            }
            catch (Exception ex) when (ex is JsonException or ArgumentException or IOException)
            {
                // Eine kaputte Vorgabe darf den Start nicht verhindern: dann gilt, was eingetragen ist.
                return null;
            }
        }
    }
}
