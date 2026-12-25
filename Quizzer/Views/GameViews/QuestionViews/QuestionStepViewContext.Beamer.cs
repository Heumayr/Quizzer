using Quizzer.Views.GameViews.QuestionViews.Typed;
using System.Windows;

namespace Quizzer.Views.GameViews.QuestionViews
{
    /// <summary>Was die Ansichten zum Platzieren wissen müssen: ob ein Schritt etwas mitbringt und was groß daneben steht.</summary>
    public partial class QuestionStepViewContext
    {
        /// <summary>Ob der Schritt selbst etwas zeigt - sonst rückt bei der Schätzfrage der richtige Wert in die Mitte.</summary>
        public bool HatSchrittinhalt => HasStepText || HasResource;

        /// <summary>Aufdeckfrage: der Text der Auflösung, erst auf dem Abschluss.</summary>
        public Visibility AufloesungstextVisibility =>
            HasStepText && Step?.IsFinish == true ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>
        /// Eigenschaftsfrage: was groß neben den Hinweisen steht - am Ende die Auflösung, davor das Medium des neuesten
        /// Hinweises. <c>null</c>, wenn es nichts zu zeigen gibt; dann behalten die Hinweise die ganze Breite.
        /// </summary>
        public StepDisplayItem? SeitenspalteItem
        {
            get
            {
                if (Step is not { IsStart: false, IsQuestionOnly: false })
                    return null;

                var item = Step.IsFinish ? FinishDisplayItem : new StepDisplayItem(this, Step, true);

                return item != null && (item.HasResource || Step.IsFinish && item.HasText) ? item : null;
            }
        }

        public Visibility SeitenspalteVisibility =>
            SeitenspalteItem != null ? Visibility.Visible : Visibility.Collapsed;
    }
}
