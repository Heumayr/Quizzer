using Quizzer.Base;
using Quizzer.Views.BuzzerViews;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.GameViews.Minispiele
{
    /// <summary>
    /// Stellvertreter-Duell im Fragefenster (M37 T10): wählt ein Team nicht, lost der Spielleiter für alle Teams ohne
    /// Stellvertreter (E1) - gelost wird am Server, was schon gewählt ist, bleibt.
    /// </summary>
    public sealed class StellvertreterAuslosung : UcViewModelBase
    {
        private readonly MinispielSteuerung minispiel;

        internal StellvertreterAuslosung(MinispielSteuerung minispiel) => this.minispiel = minispiel;

        private BuzzerControlsViewModel? BuzzerControlsViewModel => minispiel.BuzzerControlsViewModel;

        private AsyncRelayCommand? drawProxiesCommand;

        public ICommand DrawProxiesCommand
            => drawProxiesCommand ??= new AsyncRelayCommand(_ => LoseStellvertreterAsync());

        /// <summary>Nur, solange beim Stellvertreter-Duell noch ein Team wählt.</summary>
        public Visibility StellvertreterLosenVisibility
            => minispiel.SteuerungVisibility == Visibility.Visible && (minispiel.Laufend as StellvertreterAblauf)?.WahlOffen == true
                ? Visibility.Visible : Visibility.Collapsed;

        internal async Task LoseStellvertreterAsync()
        {
            if (BuzzerControlsViewModel == null || minispiel.Laufend is not StellvertreterAblauf duell)
                return;

            if (!await BuzzerControlsViewModel.DrawOpenProxiesAsync())
            {
                UserPrompt.Inform("Gerade wählt kein Team – ausgelost wird nur, solange die Wahl läuft.", MinispielSteuerung.MinispielCaption);
                return;
            }

            Klang.Tick();
            duell.ZeigeLaeuft();
        }

        /// <summary>Aus dem Ablauf: die Wahl hat sich geändert - der Knopf zum Auslosen kommt oder geht.</summary>
        internal void Geaendert() => OnPropertyChanged(nameof(StellvertreterLosenVisibility));
    }
}
