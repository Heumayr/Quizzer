using Quizzer.Base;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.Views.GameViews.Sub;

namespace Quizzer.Views.GameViews.Fragefenster
{
    /// <summary>Was Ablaufleiste und Vorlesetext vom Fragefenster lesen (AP11, M63).</summary>
    internal interface IAblaufFenster
    {
        QuestionBase? Question { get; }

        /// <summary>Alle Schritte in Spielreihenfolge, samt der ergänzten Bildschirme.</summary>
        QuestionStepResource[] QuestionOrderedSteps { get; }

        /// <summary>Was gerade am Beamer steht; <c>null</c> vor dem ersten Schritt.</summary>
        QuestionStepResource? CurrentStep { get; }

        QuestionStepResource? NextStep { get; }

        AsyncRelayCommand? OpenStepCommand { get; }

        GameGridCoordinate? Coordinate { get; }

        /// <summary>Während der Vorphase steht am Beamer ihre Regel, nicht die Frage.</summary>
        SonderregelAnzeige Sonderregel { get; }
    }
}
