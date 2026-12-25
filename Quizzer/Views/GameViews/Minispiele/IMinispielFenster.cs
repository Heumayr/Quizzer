using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.Views.BuzzerViews;

namespace Quizzer.Views.GameViews.Minispiele
{
    /// <summary>Was der Minispiel-Teil vom Fragefenster braucht (AP11) - mehr sieht er nicht.</summary>
    internal interface IMinispielFenster
    {
        GameGridCoordinate? Coordinate { get; }

        QuestionBase? Question { get; }

        /// <summary><c>null</c>, solange der Buzzer-Server nicht läuft.</summary>
        BuzzerControlsViewModel? BuzzerControlsViewModel { get; }

        /// <summary>Die Karten der Mitspieler; <c>null</c>, bevor die Zelle geladen ist.</summary>
        PlayersResultViewModel? PlayersResultViewModel { get; }

        /// <summary>Eine Vorphase (Sonderregel oder Joker-Runde) liegt auf den Telefonen - sie läuft im selben Rahmen.</summary>
        bool VorphaseLaeuft { get; }

        /// <summary>Was gerade auf den Telefonen liegt.</summary>
        BuzzerControlsLayout CurrentBuzzerLayout { get; }

        /// <summary>Was „richtig" in diesem Moment bringt.</summary>
        int PointsNowRight { get; }

        /// <summary>Öffnet das Bewertungsfenster oder holt es nach vorn.</summary>
        Task OpenResultsAsync();
    }
}
