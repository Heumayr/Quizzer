using System.Windows;
using System.Windows.Media;

namespace Quizzer.Views.GameViews
{
    /// <summary>Die Ablaufleiste: wo die Frage steht und was der nächste Schritt zeigt (M44).</summary>
    public partial class CurrentQuestionViewModel
    {
        /// <summary>Alle Schritte in Spielreihenfolge. Verglichen wird per Verweis, wie beim Weiterschalten.</summary>
        public IReadOnlyList<StepChip> StepChips
        {
            get
            {
                var laufend = Array.IndexOf(QuestionOrderedSteps, CurrentStep);

                return QuestionOrderedSteps
                    .Select((s, i) => new StepChip(s, i == laufend, i < laufend, OpenStepCommand))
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

        /// <summary>
        /// Was die Mitspieler sehen, wo die Vorschau leer bleibt: der ergänzte Start- und der
        /// Fragebildschirm tragen keinen eigenen Inhalt. Ein Minispiel zeigt dort seine Regeln.
        /// </summary>
        public string EmptyPreviewText =>
            CurrentStep == null || Question?.Typ == DataModels.Enumerations.QuestionType.Minigame ? string.Empty
            : CurrentStep.IsQuestionOnly ? "Die Mitspieler sehen jetzt die Frage."
            : CurrentStep.IsStart && !HasSomethingToShow(CurrentStep) ? "Die Mitspieler sehen nur die Fragenart – jetzt vorlesen."
            : string.Empty;

        public Visibility EmptyPreviewVisibility =>
            EmptyPreviewText.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

        /// <summary>Warnt, bevor „Weiter“ die Antwort zeigt.</summary>
        public string NextHintText =>
            NextStep == null ? "nichts mehr"
            : NextStep.IsFinish ? "Achtung: Abschluss"
            : NextStep.IsResult ? "Achtung: Lösung"
            : NextStep.IsQuestionOnly ? "nur die Frage"
            : "nur bei dir";

        public Brush NextHintBrush => NextStep is { IsFinish: true } or { IsResult: true } ? Brushes.Wheat : Brushes.LightGray;

        private void RaiseNextHint()
        {
            OnPropertyChanged(nameof(NextHintText));
            OnPropertyChanged(nameof(NextHintBrush));
        }

        private void RaiseStepFlow()
        {
            OnPropertyChanged(nameof(StepChips));
            OnPropertyChanged(nameof(StepCounterText));
            OnPropertyChanged(nameof(EmptyPreviewText));
            OnPropertyChanged(nameof(EmptyPreviewVisibility));
            RaiseNextHint();
        }
    }
}
