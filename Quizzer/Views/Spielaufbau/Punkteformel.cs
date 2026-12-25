using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using System.Runtime.CompilerServices;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>Wie viele Punkte eine Zelle wert ist und wie oft sie im Abend steigen.</summary>
    public sealed class Punkteformel(ISpielaufbauFenster fenster) : UcViewModelBase
    {
        private Game? Game => fenster.Spiel;

        public double DifficultyMultiplier
        {
            get => Game?.DifficultyMultiplier ?? 0;
            set => Setze(DifficultyMultiplier, value, spiel => spiel.DifficultyMultiplier = value);
        }

        public int DifficultyAddition
        {
            get => Game?.DifficultyAddition ?? 0;
            set => Setze(DifficultyAddition, value, spiel => spiel.DifficultyAddition = value);
        }

        public double DifficultyMinusMultiplier
        {
            get => Game?.DifficultyMinusMultiplier ?? 0;
            set => Setze(DifficultyMinusMultiplier, value, spiel => spiel.DifficultyMinusMultiplier = value);
        }

        public int DifficultyMinusAddition
        {
            get => Game?.DifficultyMinusAddition ?? 0;
            set => Setze(DifficultyMinusAddition, value, spiel => spiel.DifficultyMinusAddition = value);
        }

        public double PhaseMultiplier
        {
            get => Game?.PhaseMultiplier ?? 0;
            set => Setze(PhaseMultiplier, value, spiel => spiel.PhaseMultiplier = value);
        }

        public int PhaseAddition
        {
            get => Game?.PhaseAddition ?? 0;
            set => Setze(PhaseAddition, value, spiel => spiel.PhaseAddition = value);
        }

        /// <summary>
        /// In wie viele gleich große Blöcke der Abend zerfällt; an jeder Schwelle fragt das Spiel nach dem Phasenwechsel.
        /// Unter 1 wird auf 1 gehoben: 0 ergäbe die Anzeige „Phase 1 von 0".
        /// </summary>
        public int SuggestedPhases
        {
            get => Game?.SuggestedPhases ?? 0;
            set => Setze(SuggestedPhases, Math.Max(1, value), spiel => spiel.SuggestedPhases = Math.Max(1, value));
        }

        private void Setze<T>(T alt, T neu, Action<Game> schreibe, [CallerMemberName] string? name = null)
        {
            if (Game is not { } spiel || EqualityComparer<T>.Default.Equals(alt, neu))
                return;

            schreibe(spiel);
            OnPropertyChanged(name);
        }

        /// <summary>
        /// Ob die Formel überhaupt Punkte ergibt. Stehen „Phase Faktor“ und „Phase Zuschlag“ beide auf 0, ist jede Zelle in
        /// jeder Phase 0 Punkte wert. Das ist nie gewollt, deshalb wird abgewiesen und nicht nur gewarnt.
        /// </summary>
        internal bool TraegtOderMeldet()
        {
            if (Game is not { } spiel)
                return false;

            if (spiel.PhaseMultiplier != 0 || spiel.PhaseAddition != 0)
                return true;

            UserPrompt.Inform(
                "„Phase Faktor“ und „Phase Zuschlag“ stehen beide auf 0."
                + Environment.NewLine + Environment.NewLine
                + "Damit wäre jede Zelle 0 Punkte wert - in jeder Phase, für Plus wie Minus."
                + Environment.NewLine + Environment.NewLine
                + "Ohne Steigerung: Faktor 1, Zuschlag 0 und „Phasen im Abend“ auf 1.",
                "Spielaufbau speichern");

            return false;
        }

        /// <summary>Nach dem Laden: alle Felder neu lesen.</summary>
        internal void Melde() => OnPropertyChanged(string.Empty);
    }
}
