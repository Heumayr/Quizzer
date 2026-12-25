using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using Quizzer.Views.StaticRessources;
using System.Windows.Input;

namespace Quizzer.Views.GameViews.Spielleitung
{
    /// <summary>Die Phasen des Spielabends: vor und zurück von Hand, und die Frage danach an einer Schwelle.</summary>
    public sealed class Phasensteuerung : UcViewModelBase
    {
        private readonly ISpielleitung leitung;
        private readonly Spielfortschritt fortschritt;

        private AsyncRelayCommand? hoeherCommand;
        private AsyncRelayCommand? tieferCommand;

        internal Phasensteuerung(ISpielleitung leitung, Spielfortschritt fortschritt)
        {
            this.leitung = leitung;
            this.fortschritt = fortschritt;
        }

        private Game? Game => leitung.Game;

        /// <summary>Die Phase samt der Zahl, auf die das Spiel angelegt ist.</summary>
        public string Kopfzeile => Game switch
        {
            null => "Keine Phase",
            { SuggestedPhases: > 0 } spiel => $"Phase {spiel.Phase} von {spiel.SuggestedPhases}",
            var spiel => $"Phase {spiel.Phase}",
        };

        public ICommand HoeherCommand => hoeherCommand ??= new AsyncRelayCommand(_ => WechsleAsync(spiel => spiel.RaisePhase()));

        public ICommand TieferCommand => tieferCommand ??= new AsyncRelayCommand(_ => WechsleAsync(spiel => spiel.LowerPhase()));

        /// <summary>Beim Öffnen des Spiels: seine Phase gilt in jeder offenen Zelle.</summary>
        internal Task UebertrageAufZellenAsync() => WechsleAsync(spiel => spiel.SetPhaseAndSetCoordinatesPhase(spiel.Phase));

        private async Task WechsleAsync(Action<Game> wechsel)
        {
            if (Game is not { } spiel)
                return;

            wechsel(spiel);
            await SpeichereUndZeigeAsync();
        }

        /// <summary>
        /// Zieht den Rundenzähler nach und fragt an einer Schwelle nach dem Phasenwechsel. Die Schwellen aus
        /// <c>CalculatetThreshold</c> zählen gespielte Zellen, nicht die Nummer der nächsten Runde.
        /// <para>
        /// Der Wechsel wird abgewartet: beim Öffnen folgt gleich das nächste Speichern, und zwei gleichzeitige auf dasselbe
        /// Spiel enden in einer <c>DbUpdateConcurrencyException</c>.
        /// </para>
        /// </summary>
        internal async Task NachZugAsync()
        {
            if (Game is not { } spiel)
                return;

            var vorherigeRunde = spiel.CurrentRound;
            var gespielt = fortschritt.Gespielt;

            spiel.CurrentRound = gespielt + 1;

            if (spiel.CurrentRound > vorherigeRunde && spiel.PhaseTrashholds.Contains(gespielt)
                && UserPrompt.Confirm("Punkteschwelle erreicht. Zur nächsten Phase wechseln?", "Phasenschwelle"))
                await WechsleAsync(s => s.RaisePhase());

            fortschritt.Melde();
            Melde();
        }

        /// <summary>
        /// Schreibt den Phasenwechsel und zieht die Zellen nach. Wirft nicht: der Aufruf kommt
        /// teils aus einem synchronen Zusammenhang, in dem niemand faengt.
        /// </summary>
        private async Task SpeichereUndZeigeAsync()
        {
            try
            {
                await leitung.VMSaveAsync();

                foreach (var zelle in leitung.Zellen)
                    zelle.RefreshFromModel();
            }
            catch (Exception ex)
            {
                UserPrompt.Inform(
                    "Der Phasenwechsel liess sich nicht speichern. Das Spielfeld zeigt die neue "
                    + "Phase, in der Datenbank steht noch die alte."
                    + Environment.NewLine + Environment.NewLine + ex.Message,
                    "Phasenwechsel");
            }

            Melde();
        }

        internal void Melde() => OnPropertyChanged(nameof(Kopfzeile));
    }
}
