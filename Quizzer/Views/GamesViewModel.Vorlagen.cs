using Quizzer.DataModels.Models.Base;
using Quizzer.Views.Spielaufbau;
using System.Windows.Input;

namespace Quizzer.Views
{
    /// <summary>Anschluss der Spieleliste an den Assistenten und das Duplizieren (M51, Nummern 9 und 10).</summary>
    public partial class GamesViewModel
    {
        public ICommand WizardCommand => field ??= new AsyncRelayCommand(_ => OpenCreatedAsync(NewGameWizardView.Ask(Window)));

        public ICommand DuplicateGameCommand => field ??= new AsyncRelayCommand(
            p => WelchesSpiel(p) is { } spiel && DarfLeiten(spiel) ? OpenCreatedAsync(DuplicateGameView.Ask(spiel, Window)) : Task.CompletedTask,
            p => WelchesSpiel(p) != null);

        private Task OpenCreatedAsync(Game? spiel) => spiel == null ? Task.CompletedTask : EditGameAsync(spiel);
    }
}
