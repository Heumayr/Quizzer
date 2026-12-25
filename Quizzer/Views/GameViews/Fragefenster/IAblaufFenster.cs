using Quizzer.Base;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;

namespace Quizzer.Views.GameViews.Fragefenster
{
    /// <summary>Was die Ablaufleiste vom Fragefenster liest (AP11).</summary>
    internal interface IAblaufFenster
    {
        QuestionBase? Question { get; }

        /// <summary>Alle Schritte in Spielreihenfolge, samt der ergänzten Bildschirme.</summary>
        QuestionStepResource[] QuestionOrderedSteps { get; }

        /// <summary>Was gerade am Beamer steht; <c>null</c> vor dem ersten Schritt.</summary>
        QuestionStepResource? CurrentStep { get; }

        QuestionStepResource? NextStep { get; }

        AsyncRelayCommand? OpenStepCommand { get; }
    }
}
