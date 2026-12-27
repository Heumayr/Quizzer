using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using System.Windows;
using System.Windows.Media;

namespace Quizzer.Views.GameViews.Fragefenster
{
    /// <summary>Die Ablaufleiste: wo die Frage steht und was der nächste Schritt zeigt (M44).</summary>
    public sealed class Ablaufleiste : UcViewModelBase
    {
        private readonly IAblaufFenster fenster;

        internal Ablaufleiste(IAblaufFenster fenster) => this.fenster = fenster;

        private QuestionStepResource[] QuestionOrderedSteps => fenster.QuestionOrderedSteps;

        private QuestionStepResource? CurrentStep => fenster.CurrentStep;

        private QuestionStepResource? NextStep => fenster.NextStep;

        /// <summary>Alle Schritte in Spielreihenfolge. Verglichen wird per Verweis, wie beim Weiterschalten.</summary>
        public IReadOnlyList<StepChip> StepChips
        {
            get
            {
                var laufend = Array.IndexOf(QuestionOrderedSteps, CurrentStep);

                return QuestionOrderedSteps
                    .Select((s, i) => new StepChip(s, i == laufend, i < laufend, fenster.OpenStepCommand))
                    .ToList();
            }
        }

        public string StepCounterText
        {
            get
            {
                var anzahl = QuestionOrderedSteps.Length;
                var laufend = Array.IndexOf(QuestionOrderedSteps, CurrentStep);

                if (anzahl == 0)
                    return "Keine Schritte";

                return laufend < 0 ? $"Noch nicht begonnen · {anzahl} Schritte" : $"Schritt {laufend + 1} von {anzahl}";
            }
        }

        /// <summary>Warnt, bevor „Weiter“ die Antwort zeigt.</summary>
        public string NextHintText =>
            NextStep == null ? "nichts mehr"
            : NextStep.IsFinish ? "Achtung: Abschluss"
            : NextStep.IsResult ? "Achtung: Lösung"
            : NextStep.IsQuestionOnly ? "nur die Frage"
            : "nur bei dir";

        public Brush NextHintBrush => NextStep is { IsFinish: true } or { IsResult: true } ? Brushes.Wheat : Brushes.LightGray;

        /// <summary>
        /// „Als Nächstes“ und „Abschluss“. Ein Minispiel mit eigener Tafel zeigte dort dieselbe Tafel noch zweimal, und die große
        /// darüber war auf dem Laptop unten abgeschnitten (M82).
        /// </summary>
        public Visibility VorschauVisibility => HatEigeneTafel ? Visibility.Collapsed : Visibility.Visible;

        /// <summary>Über wie viele Zeilen die große Karte reicht.</summary>
        public int Hauptkartenzeilen => HatEigeneTafel ? 2 : 1;

        private bool HatEigeneTafel => fenster.Question is MinigameQuestion { HasOwnBoard: true };

        internal void RaiseNextHint()
        {
            OnPropertyChanged(nameof(NextHintText));
            OnPropertyChanged(nameof(NextHintBrush));
        }

        internal void RaiseStepFlow()
        {
            OnPropertyChanged(nameof(StepChips));
            OnPropertyChanged(nameof(StepCounterText));
            OnPropertyChanged(nameof(VorschauVisibility));
            OnPropertyChanged(nameof(Hauptkartenzeilen));
            RaiseNextHint();
        }
    }
}
