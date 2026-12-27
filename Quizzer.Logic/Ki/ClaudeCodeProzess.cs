using System.Diagnostics;
using System.Text;

namespace Quizzer.Logic.Ki
{
    /// <summary>Ein laufendes Claude Code: eine Zeile JSON hinein, Zeilen JSON heraus. Tests stellen es nach.</summary>
    internal interface IClaudeCodeProzess : IDisposable
    {
        TextWriter Eingabe { get; }

        TextReader Ausgabe { get; }

        /// <summary>Was auf der Fehlerausgabe stand - vollständig erst nach dem Ende.</summary>
        Task<string> FehlertextAsync();
    }

    /// <summary>
    /// Claude Code ohne Fenster (M71). <b>Es kann nur antworten:</b> keine Werkzeuge, keine MCP-Server, keine eigenen
    /// Einstellungen oder Hooks des Nutzers - sonst könnte ein Text aus einem abgerufenen Link Befehle auf dem Rechner auslösen.
    /// Endet Quizzer, schließt sich die Eingabe, und Claude Code beendet sich von selbst.
    /// </summary>
    internal sealed class ClaudeCodeProzess : IClaudeCodeProzess
    {
        private readonly Process prozess;
        private readonly Task<string> fehlertext;

        private ClaudeCodeProzess(Process prozess)
        {
            this.prozess = prozess;
            fehlertext = prozess.StandardError.ReadToEndAsync();
        }

        public TextWriter Eingabe => prozess.StandardInput;

        public TextReader Ausgabe => prozess.StandardOutput;

        public Task<string> FehlertextAsync() => fehlertext;

        public static ClaudeCodeProzess Starte(string programm, string? modell, KiAuftrag auftrag)
            => new(Process.Start(Startangaben(programm, modell, auftrag)) ?? throw new KiFehler("Claude Code ließ sich nicht starten."));

        internal static ProcessStartInfo Startangaben(string programm, string? modell, KiAuftrag auftrag)
        {
            var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

            var angaben = new ProcessStartInfo(programm)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardInputEncoding = utf8,
                StandardOutputEncoding = utf8,
                StandardErrorEncoding = utf8,
                WorkingDirectory = Path.GetTempPath(),
            };

            string[] argumente =
            [
                "-p", "--input-format", "stream-json", "--output-format", "stream-json", "--verbose",
                "--tools", "", "--strict-mcp-config", "--setting-sources", "", "--disable-slash-commands", "--no-session-persistence",
                "--system-prompt", auftrag.System,
                "--json-schema", auftrag.Schema.GetRawText(),
            ];

            foreach (var a in argumente)
                angaben.ArgumentList.Add(a);

            if (!string.IsNullOrWhiteSpace(modell))
            {
                angaben.ArgumentList.Add("--model");
                angaben.ArgumentList.Add(modell.Trim());
            }

            // Als Umgebungsvariable statt --effort: eine ältere Fassung überliest sie, an einem fremden Schalter bricht sie ab.
            if (auftrag.Zuegig)
                angaben.Environment["CLAUDE_CODE_EFFORT_LEVEL"] = "low";

            // Mit -p gälte ein Schlüssel aus der Umgebung ohne Rückfrage vor der Anmeldung - und kostete extra.
            angaben.Environment.Remove("ANTHROPIC_API_KEY");
            angaben.Environment.Remove("ANTHROPIC_AUTH_TOKEN");

            return angaben;
        }

        public void Dispose()
        {
            try
            {
                prozess.Kill(entireProcessTree: true);
            }
            catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                // Schon beendet.
            }

            prozess.Dispose();
        }
    }
}
