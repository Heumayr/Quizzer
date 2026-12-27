using Quizzer.Base;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Input;

namespace Quizzer.Views.Hilfe
{
    /// <summary>
    /// Öffnet das mitgelieferte Handbuch im Browser (M82) - mit F1 in jedem Fenster, gleich beim passenden Abschnitt. Bis dahin lag
    /// es nur im Quelltext, und wer das Programm bekam, wusste nichts davon.
    /// </summary>
    public static class Handbuch
    {
        internal static string Pfad { get; set; } = Path.Combine(AppContext.BaseDirectory, "handbuch.html");

        /// <summary>Tests setzen hier etwas ein, das keinen Browser startet.</summary>
        internal static Action<string> Starte { get; set; } = StarteBrowser;

        public static ICommand OeffnenCommand { get; } = new RelayCommand(_ => Oeffne(null));

        /// <param name="abschnitt">Die <c>id</c> im Handbuch; <c>null</c> öffnet es am Anfang.</param>
        public static void Oeffne(string? abschnitt)
        {
            if (!File.Exists(Pfad))
            {
                UserPrompt.Inform($"Das Handbuch fehlt neben dem Programm:\n{Pfad}", "Handbuch");
                return;
            }

            try
            {
                Starte(abschnitt == null ? Pfad : Sprungseite(abschnitt));
            }
            catch (Exception e) when (e is Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException)
            {
                UserPrompt.Inform($"Das Handbuch ließ sich nicht öffnen: {e.Message}\n\n{Pfad}", "Handbuch");
            }
        }

        /// <summary>
        /// Eine kleine Seite, die auf den Abschnitt weiterleitet. Windows öffnet Dateien nur ohne Sprungmarke: aus
        /// <c>handbuch.html#joker</c> würde das ganze Handbuch, oben angefangen.
        /// </summary>
        private static string Sprungseite(string abschnitt)
        {
            var ziel = $"{new Uri(Pfad).AbsoluteUri}#{abschnitt}";
            var seite = Path.Combine(Path.GetTempPath(), "quizzer-handbuch.html");

            File.WriteAllText(seite, $"""
                <!DOCTYPE html>
                <html lang="de"><head><meta charset="utf-8"><title>Quizzer Handbuch</title>
                <meta http-equiv="refresh" content="0;url={ziel}"></head>
                <body><a href="{ziel}">Zum Handbuch</a></body></html>
                """);

            return seite;
        }

        private static void StarteBrowser(string datei)
        {
            using var _ = Process.Start(new ProcessStartInfo(datei) { UseShellExecute = true });
        }
    }
}
