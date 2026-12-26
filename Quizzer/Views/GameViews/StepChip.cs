using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using System.Windows.Input;

namespace Quizzer.Views.GameViews
{
    /// <summary>Ein Schritt in der Ablaufleiste des Fragefensters (M44).</summary>
    /// <remarks>Meldet Änderungen, obwohl sich nichts ändert: sonst hält WPF ihn samt Fragefenster fest (M75, FP5).</remarks>
    public sealed class StepChip : UcViewModelBase
    {
        private const int DetailLength = 60;

        public StepChip(QuestionStepResource step, bool isCurrent, bool isShown, ICommand? openCommand)
        {
            Step = step;
            IsCurrent = isCurrent;
            IsShown = isShown;
            OpenCommand = openCommand;
        }

        public QuestionStepResource Step { get; }

        /// <summary>Steht dieser Schritt gerade auf dem Beamer?</summary>
        public bool IsCurrent { get; }

        /// <summary>Liegt er schon hinter dem laufenden Schritt?</summary>
        public bool IsShown { get; }

        /// <summary>Am Eintrag selbst, weil eine <c>InputBinding</c> keinen Vorfahren findet.</summary>
        public ICommand? OpenCommand { get; }

        /// <summary>Zustand und Lösung stehen als Zeichen da, nie nur als Farbe.</summary>
        public string Title => (IsCurrent ? "▶ " : string.Empty) + Name + (Step.IsResult ? " ✓" : string.Empty);

        private string Name =>
            Step.IsStart ? "Start"
            : Step.IsQuestionOnly ? "Frage"
            : Step.IsFinish ? "Abschluss"
            : string.IsNullOrWhiteSpace(Step.QuestionViewKey) ? "Schritt"
            : Step.QuestionViewKey;

        public string Detail
        {
            get
            {
                var text = FullText.ReplaceLineEndings(" ");

                return text.Length <= DetailLength ? text : text[..DetailLength] + "…";
            }
        }

        private string FullText =>
            !string.IsNullOrWhiteSpace(Step.Designation) ? Step.Designation
            : !string.IsNullOrWhiteSpace(Step.StepText) ? Step.StepText
            : Step.HasResource ? "Medium"
            : string.Empty;

        public string ToolTip
        {
            get
            {
                var zeilen = new List<string>();

                if (FullText.Length > 0)
                    zeilen.Add(FullText);

                if (Step.IsResult)
                    zeilen.Add("✓ Gehört zur Lösung.");

                zeilen.Add(IsCurrent
                    ? "Steht gerade auf dem Beamer."
                    : "Doppelklick zeigt diesen Schritt auf dem Beamer.");

                return string.Join(Environment.NewLine, zeilen);
            }
        }
    }
}
