namespace Quizzer.Logic.Ki
{
    /// <summary>
    /// Findet Claude Code auf diesem Rechner (M71). Gesucht wird die <c>claude.exe</c>, nie die <c>claude.cmd</c> von npm:
    /// durch <c>cmd.exe</c> kämen Systemtext und Schema (Anführungszeichen, Zeilenumbrüche) zerstört an.
    /// </summary>
    public static class ClaudeCodeSuche
    {
        /// <param name="vorgabe">Ein selbst eingetragener Pfad geht vor; gibt es ihn nicht, wird nicht heimlich ein anderer genommen.</param>
        public static string? Finde(string? vorgabe) => Finde(
            vorgabe,
            (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator),
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            File.Exists);

        internal static string? Finde(
            string? vorgabe, IEnumerable<string> pfad, string profil, string appData, string localAppData, Func<string, bool> gibtEs)
        {
            if (!string.IsNullOrWhiteSpace(vorgabe))
                return gibtEs(vorgabe.Trim().Trim('"')) ? vorgabe.Trim().Trim('"') : null;

            // Der PATH eines laufenden Programms ist der von dessen Start - eine frische Installation steht nur an ihrem festen Ort.
            string[] ordner =
            [
                .. pfad.Select(o => o.Trim().Trim('"')).Where(o => o.Length > 0),
                Path.Combine(profil, ".local", "bin"),
                Path.Combine(localAppData, "Microsoft", "WinGet", "Links"),
                Path.Combine(appData, "npm"),
            ];

            return ordner
                .SelectMany(o => new[]
                {
                    Path.Combine(o, "claude.exe"),
                    Path.Combine(o, "node_modules", "@anthropic-ai", "claude-code", "bin", "claude.exe"),
                })
                .FirstOrDefault(gibtEs);
        }
    }
}
