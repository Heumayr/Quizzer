using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Spielablauf;
using Quizzer.Views.StaticRessources;
using System.Windows.Input;

namespace Quizzer.Views.GameViews.Spielleitung
{
    /// <summary>Die letzte Wertung zuruecknehmen (V5) - eine Stufe, mit Rueckfrage.</summary>
    public sealed class Wertungsruecknahme : UcViewModelBase
    {
        private readonly ISpielleitung leitung;

        internal Wertungsruecknahme(ISpielleitung leitung) => this.leitung = leitung;

        private Game? Game => leitung.Game;

        private LetzteWertung? letzteWertung;

        internal void Merke(LetzteWertung? merk)
        {
            letzteWertung = merk;
            OnPropertyChanged(nameof(ToolTip));
            CommandManager.InvalidateRequerySuggested();
        }

        public string ToolTip => letzteWertung?.Zelle.QuestionBase?.Designation is { Length: > 0 } frage
            ? $"Nimmt die Wertung für „{frage}“ zurück - Punkte, erledigt, wer auswählt. Eine Stufe."
            : "Nimmt die Wertung der zuletzt gespielten Frage zurück. Noch nichts gewertet.";

        private AsyncRelayCommand? zuruecknehmenCommand;

        /// <summary>V5: die letzte Wertung zurücknehmen - mit Rückfrage, die sagt, wer was verliert.</summary>
        public ICommand ZuruecknehmenCommand => zuruecknehmenCommand ??= new AsyncRelayCommand(NimmZurueckAsync, _ => letzteWertung != null);

        private async Task NimmZurueckAsync(object? _)
        {
            if (Game == null || letzteWertung is not { } merk)
                return;

            if (!UserPrompt.Confirm(merk.Beschreibung(Game), "Wertung zurücknehmen"))
                return;

            try
            {
                await merk.NimmZurueckAsync(Game);
                await leitung.VMSaveAsync();
            }
            catch (Exception ex)
            {
                ExceptionManager.HandleException(ex);
                return;
            }

            Merke(null);
            leitung.Aussetzer.NimmZurueck();

            leitung.Zellen.FirstOrDefault(c => c.Coordinate == merk.Zelle)?.RefreshFromModel();
            leitung.StatsContext.UpdateScores(leitung.IsGameFinished);
            leitung.ChoosingPlayerChanged();
            await leitung.UpdateGameStateAsync();
            leitung.GamePlayerViewModel?.RefreshFinishState();
        }
    }
}
