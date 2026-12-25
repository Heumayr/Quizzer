using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions;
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

        /// <summary>
        /// Was die Mitspieler sehen, wo die Vorschau leer bleibt: der ergänzte Start- und der
        /// Fragebildschirm tragen keinen eigenen Inhalt. Ein Minispiel zeigt dort seine Regeln.
        /// </summary>
        public string EmptyPreviewText =>
            CurrentStep == null || fenster.Question?.Typ == QuestionType.Minigame ? string.Empty
            : CurrentStep.IsQuestionOnly ? "Die Mitspieler sehen jetzt die Frage."
            : CurrentStep.IsStart && !CurrentQuestionViewModel.HasSomethingToShow(CurrentStep) ? "Die Mitspieler sehen nur die Fragenart – jetzt vorlesen."
            : string.Empty;

        /// <summary>Unten, wo die Vorschau der Spielleitung schon etwas zeigt (Lösung, Ziel, Liste) - mittig stünde der Satz darauf.</summary>
        public VerticalAlignment EmptyPreviewAlignment => fenster.Question is { } frage
            && (QuestionTypeProfiles.For(frage.Typ).NeedsContentStep || Eingabewertung.Loesung(frage).Length > 0)
                ? VerticalAlignment.Bottom
                : VerticalAlignment.Center;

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

        internal void RaiseNextHint()
        {
            OnPropertyChanged(nameof(NextHintText));
            OnPropertyChanged(nameof(NextHintBrush));
        }

        internal void RaiseStepFlow()
        {
            OnPropertyChanged(nameof(StepChips));
            OnPropertyChanged(nameof(StepCounterText));
            OnPropertyChanged(nameof(EmptyPreviewText));
            OnPropertyChanged(nameof(EmptyPreviewVisibility));
            OnPropertyChanged(nameof(EmptyPreviewAlignment));
            RaiseNextHint();
        }
    }
}
