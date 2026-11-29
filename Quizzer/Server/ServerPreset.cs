using Quizzer.DataModels;
using System.IO;
using System.Text.Json;

namespace Quizzer.Server
{
    /// <summary>
    /// Die Serveradresse, die ein Paket mitbringt (M38): <c>server-vorgabe.json</c> neben Quizzer.exe,
    /// geschrieben von <c>wpf-paket.ps1 -ServerUrl</c>. So startet ein weitergegebenes Paket gleich im
    /// Servermodus, und die Domain steht trotzdem nicht im Repo (F-M36-01).
    /// </summary>
    public static class ServerPreset
    {
        public const string FileName = "server-vorgabe.json";

        /// <summary>Wo die Datei gesucht wird (der Programmordner); Tests setzen einen eigenen.</summary>
        internal static string Folder { get; set; } = AppContext.BaseDirectory;

        private sealed record Inhalt(string? ServerUrl);

        /// <summary>
        /// Übernimmt die Vorgabe in die Einstellungen, solange dort keine Serveradresse steht - eine
        /// eingetragene gewinnt immer, auch eine abgeschaltete. Gibt zurück, ob geschrieben wurde.
        /// </summary>
        public static bool ApplyIfUnset()
        {
            var url = Read();
            if (url == null || !string.IsNullOrWhiteSpace(UserSettings.Load().ServerUrl))
                return false;

            UserSettings.SaveServer(true, url, null, null);
            return true;
        }

        /// <summary>Die Adresse aus der Datei, oder <c>null</c>, wenn es keine brauchbare gibt.</summary>
        private static string? Read()
        {
            var pfad = Path.Combine(Folder, FileName);
            if (!File.Exists(pfad))
                return null;

            try
            {
                var url = JsonSerializer.Deserialize<Inhalt>(File.ReadAllText(pfad))?.ServerUrl;
                if (string.IsNullOrWhiteSpace(url))
                    return null;

                ServerSession.NormalizeUrl(url);
                return url.Trim();
            }
            catch (Exception ex) when (ex is JsonException or ArgumentException or IOException)
            {
                // Eine kaputte Vorgabe darf den Start nicht verhindern: dann gilt, was eingetragen ist.
                return null;
            }
        }
    }
}
