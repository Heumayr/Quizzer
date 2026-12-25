using Quizzer.Views.GameViews.Fragefenster;
using Quizzer.Views.GameViews.Top10;
using System.Windows;

namespace Quizzer.Views.GameViews.QuestionViews
{
    /// <summary>„Wo ist das?" und „Top 10" (M54): was die Ansichten dazu brauchen und wann die Lösung zu sehen ist.</summary>
    public partial class QuestionStepViewContext
    {
        public Top10Steuerung? Top10 => Owner?.Top10;

        internal Schaetzauswertung? Schaetzung => Owner?.Schaetzung;

        /// <summary>Die Spielleitung sieht die Lösung immer, alle anderen erst auf dem Abschluss.</summary>
        internal bool ZeigtLoesung => IsMasterView || Step?.IsFinish == true;

        public Visibility TafelVisibility => ZeigtLoesung ? Visibility.Collapsed : Visibility.Visible;

        public Visibility LoesungstafelVisibility => ZeigtLoesung ? Visibility.Visible : Visibility.Collapsed;
    }
}
