using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Sperre;
using Quizzer.ViewModels;
using Quizzer.Views.GameViews.Sub;
using System.Windows;

namespace Quizzer.Views.GameViews.Spielleitung
{
    /// <summary>Was die Teile des Spielleiterfensters von ihm brauchen.</summary>
    internal interface ISpielleitung
    {
        Game? Game { get; }

        Window? Window { get; }

        GamePlayerViewModel GamePlayerViewModel { get; }

        StatsContext StatsContext { get; }

        /// <summary>Alle spielbaren Zellen sind abgeschlossen.</summary>
        bool IsGameFinished { get; }

        IEnumerable<GameGridCoordinateViewModel> Zellen { get; }

        /// <summary>Wer die nächste Frage aussetzt.</summary>
        Aussetzer Aussetzer { get; }

        Task VMSaveAsync();

        /// <summary>Nach einem Zug oder seiner Rücknahme: Runde, Schwelle und Anzeige nachziehen.</summary>
        Task UpdateGameStateAsync();

        /// <summary>Nach jedem Wechsel des Wählers.</summary>
        void ChoosingPlayerChanged();
    }
}
