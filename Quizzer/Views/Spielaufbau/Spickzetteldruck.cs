using Quizzer.Base;
using Quizzer.DataModels.Questions.Spielaufbau;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Views.HelperViewModels;
using System.ComponentModel;
using System.IO;
using System.Windows.Input;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>
    /// „Spickzettel drucken" (M82): schreibt alle Fragen des Spiels mit Lösung in eine Seite und öffnet sie im Browser. Dort lässt sie
    /// sich drucken oder als PDF speichern, ohne dass die Anwendung einen Drucker kennen muss.
    /// </summary>
    public sealed class Spickzetteldruck(ISpielaufbauFenster fenster) : UcViewModelBase
    {
        /// <summary>Immer dieselbe Datei: so liegen nicht nach jedem Abend mehr Lösungen auf dem Rechner.</summary>
        internal static string Datei { get; set; } = Path.Combine(Path.GetTempPath(), "Quizzer", "Spickzettel.html");

        /// <summary>Tests setzen hier etwas ein, das keinen Browser startet.</summary>
        internal static Action<Uri> Starte { get; set; } = Quellenoeffner.StarteBrowser;

        public ICommand DruckeCommand => field ??= new AsyncRelayCommand(_ => DruckeAsync());

        private async Task DruckeAsync()
        {
            if (fenster.Spiel is not { } spiel)
                return;

            using var questions = new QuestionBasesController();
            var fragen = await questions.GetManyAsync(spiel.SpielbareZellen.Select(z => z.QuestionBaseId!.Value));

            if (fragen.Count == 0)
            {
                UserPrompt.Inform("Im Spielfeld liegen noch keine Fragen.", "Spickzettel");
                return;
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Datei)!);
                await File.WriteAllTextAsync(Datei, SpickzettelSeite.Schreibe(Spickzettel.Lies(spiel, fragen), DateTime.Now));
                Starte(new Uri(Datei));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException)
            {
                UserPrompt.Inform($"Der Spickzettel ließ sich nicht öffnen: {e.Message}\n\n{Datei}", "Spickzettel");
            }
        }
    }
}
