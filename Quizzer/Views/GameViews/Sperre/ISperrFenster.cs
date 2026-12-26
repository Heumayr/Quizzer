using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Sperre;
using Quizzer.Views.BuzzerViews;

namespace Quizzer.Views.GameViews.Sperre
{
    /// <summary>Was die Sperre nach falscher Antwort vom Fragefenster braucht.</summary>
    internal interface ISperrFenster
    {
        GameGridCoordinate? Coordinate { get; }

        QuestionBase? Question { get; }

        QuestionStepResource[] QuestionOrderedSteps { get; }

        QuestionStepResource? CurrentStep { get; }

        /// <summary>Was für diese Frage auf den Telefonen liegt.</summary>
        BuzzerControlsLayout AntwortLayout { get; }

        /// <summary>Die Zelle ist abgeschlossen oder seit dem Öffnen gewertet.</summary>
        bool IstGespielt { get; }

        /// <summary>Wer an der nächsten Frage aussetzt; <c>null</c> ohne Spielleiterfenster.</summary>
        Aussetzer? Aussetzer { get; }

        BuzzerControlsViewModel? BuzzerControlsViewModel { get; }
    }
}
