using System.Text;

namespace Quizzer.DataModels
{
    /// <summary>
    /// Schreibt Fehler in eine Datei je Tag (M82). Bis dahin gab es nur das Fehlerfenster: war es weggeklickt oder das Programm
    /// ganz weg, ließ sich am nächsten Tag nichts mehr nachsehen.
    /// <para>
    /// <b>Wirft nie und wartet auf nichts</b> - ein voller oder gesperrter Datenträger darf den Fehler, der gerade gemeldet wird,
    /// nicht durch einen zweiten ersetzen.
    /// </para>
    /// </summary>
    public static class Fehlerprotokoll
    {
        /// <summary>So viele Tage bleiben liegen.</summary>
        internal const int Aufbewahrt = 14;

        /// <summary>Mehr schreibt ein Tag nicht - ein Fehler in einer Schleife füllte sonst die Platte.</summary>
        internal const long HoechsteGroesse = 2 * 1024 * 1024;

        private const string Muster = "quizzer-*.log";

        private static readonly object Sperre = new();

        /// <summary>Neben <c>settings.json</c> im Benutzerordner; ein Testlauf ist damit schon umgelenkt.</summary>
        public static string Ordner => Path.Combine(UserSettings.Folder, "Protokoll");

        public static string DateiFuer(DateTime tag) => Path.Combine(Ordner, $"quizzer-{tag:yyyy-MM-dd}.log");

        /// <summary>Eine Ausnahme samt Stapel.</summary>
        /// <param name="bereich">Wo sie aufkam, etwa „Oberfläche" oder „Buzzer-Server".</param>
        public static void Schreibe(string bereich, Exception fehler) => Schreibe(bereich, fehler.ToString());

        public static void Schreibe(string bereich, string text) => Schreibe(bereich, text, DateTime.Now);

        internal static void Schreibe(string bereich, string text, DateTime jetzt)
        {
            try
            {
                lock (Sperre)
                {
                    Directory.CreateDirectory(Ordner);

                    var datei = DateiFuer(jetzt);
                    var neu = !File.Exists(datei);

                    if (!neu && new FileInfo(datei).Length > HoechsteGroesse)
                        return;

                    File.AppendAllText(datei, $"{jetzt:yyyy-MM-dd HH:mm:ss.fff} [{bereich}] {text}{Environment.NewLine}", Encoding.UTF8);

                    if (neu)
                        RaeumeAuf();
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or System.Security.SecurityException)
            {
                // Kein Protokoll ist kein Grund, etwas anzuhalten.
            }
        }

        /// <summary>Der Name trägt das Datum, also ist die Reihenfolge der Namen die der Tage.</summary>
        private static void RaeumeAuf()
        {
            foreach (var alt in Directory.GetFiles(Ordner, Muster).OrderDescending(StringComparer.Ordinal).Skip(Aufbewahrt))
                File.Delete(alt);
        }
    }
}
