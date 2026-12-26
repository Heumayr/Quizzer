using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;

namespace Quizzer.Views.GameViews.Fragefenster
{
    /// <summary>Was die Steuerung der Aufdeckfrage vom Fragefenster braucht (AP11) - mehr sieht sie nicht.</summary>
    internal interface IAufdeckFenster
    {
        QuestionBase? Question { get; }

        QuestionStepResource? CurrentStep { get; }

        QuestionStepResource? NextStep { get; }

        bool IsDone { get; }

        /// <summary>Ob die Frage noch hinter einer Vorphase wartet.</summary>
        bool VorphaseLaeuft { get; }

        /// <summary>Wie „Weiter (Enter)".</summary>
        void Weiter();
    }
}
