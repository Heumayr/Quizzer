using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions;
using Quizzer.Views.GameViews.QuestionViews;
using System.Windows.Input;

namespace Quizzer.Views.GameViews
{
    /// <summary>
    /// Der Weg durch die Schritte einer Frage: welcher gerade auf dem Beamer steht, welcher als
    /// nächster kommt, und die Rückfragen davor.
    /// </summary>
    public partial class CurrentQuestionViewModel
    {
        public QuestionStepResource[] QuestionOrderedSteps => Question?.OrderedSteps ?? [];

        private QuestionStepResource? currentStep;

        public QuestionStepResource? CurrentStep
        {
            get => currentStep;
            set
            {
                var vorher = currentStep;
                currentStep = value;
                Aufdecken.SchrittGewechselt(vorher); // M78: vor dem Zeichnen - was von Hand galt, gilt dem alten Schritt
                OnPropertyChanged();
                OnPropertyChanged(nameof(CurrentStepContext));
                Leiste.RaiseStepFlow();
                Vorlesen.Melde();
                Kopf.MeldePunkte();
                PlayersResultViewModel?.MeldeGewinnerwerte();
                DeckeAntwortenAuf();
                Regeln.Beratungszeit.StarteWennLesbar(); // R5-5
                Antwortzeit.SchrittGewechselt();
                Sperre.SchrittGewechselt();
            }
        }

        /// <summary>Die Telefone ziehen mit dem Beamer nach (M62) - vor den Uhren, die auf die letzte Antwort warten.</summary>
        private void DeckeAntwortenAuf()
        {
            if (Aufdeckung.Zeige(currentStep) && Question is { } frage && Aufdeckung.Tasten is { } tasten)
                _ = BuzzerControlsViewModel?.RevealKeysAsync(frage.Id, tasten);
        }

        private QuestionStepResource? finishStep;

        public QuestionStepResource? FinishStep
        {
            get => finishStep;
            set
            {
                finishStep = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(FinishStepContext));
            }
        }

        private QuestionStepResource? nextStep;

        public QuestionStepResource? NextStep
        {
            get => nextStep;
            set
            {
                nextStep = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(NextStepContext));
                Leiste.RaiseNextHint();
            }
        }

        public QuestionStepViewContext CurrentStepContext
        {
            get
            {
                var current = new QuestionStepViewContext()
                {
                    Owner = this,
                    Step = CurrentStep,
                    IsMasterView = true,
                    DisplayLayoutMode = Question?.StepDisplayLayoutMode ?? StepDisplayLayoutMode.Vertical
                };

                GamePlayerViewModel?.SetView(QuestionStepViewContext.CloneForDifferentView(current, false, Question?.StepDisplayLayoutMode ?? StepDisplayLayoutMode.Vertical));
                return current;
            }
        }

        public QuestionStepViewContext FinishStepContext => new()
        {
            Owner = this,
            Step = FinishStep,
            IsMasterView = true,
            DisplayLayoutMode = Question?.StepDisplayLayoutMode ?? StepDisplayLayoutMode.Vertical,
        };

        public QuestionStepViewContext NextStepContext => new()
        {
            Owner = this,
            Step = NextStep,
            IsMasterView = true,
            DisplayLayoutMode = Question?.StepDisplayLayoutMode ?? StepDisplayLayoutMode.Vertical,
        };

        private AsyncRelayCommand? _startStepCommand;
        public AsyncRelayCommand? StartStepCommnad => _startStepCommand ??= new AsyncRelayCommand(StartStepAsync);

        private async Task StartStepAsync(object? arg)
        {
            CurrentStep = Question?.OrderedSteps.FirstOrDefault();
            NextStep = Question?.GetNextStep(CurrentStep);
        }

        private AsyncRelayCommand? _nextStepCommand;
        public AsyncRelayCommand? NextStepCommnad => _nextStepCommand ??= new AsyncRelayCommand(NextStepAsync);

        private async Task NextStepAsync(object? arg)
        {
            SetStepsView(CurrentStep);
        }

        private void SetStepsView(QuestionStepResource? currentStep, bool up = true)
        {
            if (Question == null)
            {
                UserPrompt.Inform("Keine Frage gesetzt.");
                return;
            }

            // Eine Frage ohne Schritte hat nichts zum Aufdecken. Bis 2026-09-06 lief das in
            // Last() auf einer leeren Folge und riss ein Fehlerfenster samt Stapelspur auf -
            // beim ersten Enter, vor Publikum.
            if (Question.OrderedSteps.Length == 0)
            {
                UserPrompt.Inform(
                    "Diese Frage hat keine Schritte. Im Frage-Editor mindestens einen anlegen, "
                    + "sonst gibt es nichts aufzudecken.",
                    "Frage ohne Schritte");

                return;
            }

            if (up)
            {
                if (CurrentStep == Question.OrderedSteps.Last())
                {
                    //MessageBox.Show("End reached");
                    return;
                }

                bool flowControl = Proceed(NextStep);
                if (!flowControl)
                {
                    return;
                }

                CurrentStep = NextStep;
                NextStep = Question.GetNextStep(CurrentStep);
            }
            else
            {
                if (CurrentStep == Question.OrderedSteps.First())
                {
                    //MessageBox.Show("Start reached");
                    return;
                }

                NextStep = CurrentStep;
                CurrentStep = Question.GetStepBehind(CurrentStep);
            }
        }

        private bool Proceed(QuestionStepResource? next)
        {
            if (Question == null || next == null)
                return true;

            if (Question.WarnOnResultStep
                && ((next?.IsResult ?? false) && (!CurrentStep?.IsResult ?? true))
                && !UserPrompt.Confirm("Der nächste Schritt ist die Lösung. Trotzdem weiter?", "Lösungsschritt voraus"))
            {
                return false;
            }

            if (Question.WarnOnFinishStep
                && ((next?.IsFinish ?? false) && (!CurrentStep?.IsFinish ?? true))
                && !UserPrompt.Confirm("Der nächste Schritt ist der Abschluss. Trotzdem weiter?", "Abschlussschritt voraus"))
            {
                return false;
            }

            return true;
        }

        private AsyncRelayCommand? _backStepCommand;
        public AsyncRelayCommand? BackStepCommnad => _backStepCommand ??= new AsyncRelayCommand(BackStepAsync);

        private async Task BackStepAsync(object? arg)
        {
            SetStepsView(CurrentStep, false);
        }

        private AsyncRelayCommand? _openStepCommand;

        public AsyncRelayCommand? OpenStepCommand => _openStepCommand ??= new AsyncRelayCommand(OpenStepAsync);

        private async Task OpenStepAsync(object? arg)
        {
            if (Question == null)
            {
                UserPrompt.Inform("Keine Frage gesetzt.");
                return;
            }

            if (arg is not QuestionStepResource gewaehlt || gewaehlt == CurrentStep) return;

            bool flowControl = Proceed(gewaehlt);
            if (!flowControl)
            {
                return;
            }

            CurrentStep = gewaehlt;
            NextStep = Question.GetNextStep(CurrentStep);
        }

        private AsyncRelayCommand? saveIsDoneFinishStateCommand;
        public ICommand SaveIsDoneFinishStateCommand => saveIsDoneFinishStateCommand ??= new AsyncRelayCommand(SaveIsDoneFinishStateAsync);

        /// <summary>
        /// Schliesst die Zelle ab und stellt den Abschlussschritt auf den Spielerbildschirm.
        /// Hat der Abschlussschritt nichts zu zeigen, bleibt der zuletzt gezeigte stehen - sonst wird der Beamer leer.
        /// <c>FinishStep</c> ist <c>null</c> nur bei einer Frage ganz ohne Schritte; sonst ergaenzt
        /// <c>CalculateOrderdSteps</c> einen leeren.
        /// </summary>
        private async Task SaveIsDoneFinishStateAsync(object? commandParameter)
        {
            IsDone = true;
            Antwortzeit.Beende();
            Aufdecken.Beende();

            await VMSaveAsync();

            if (HasSomethingToShow(finishStep)
                || (finishStep != null && Question != null && QuestionTypeProfiles.For(Question.Typ).FinishShowsSolution))
                CurrentStep = finishStep;

            NextStep = null;
        }

        /// <summary>Ob ein Schritt Text oder ein Medium mitbringt.</summary>
        internal static bool HasSomethingToShow(QuestionStepResource? step)
        {
            if (step == null)
                return false;

            return !string.IsNullOrWhiteSpace(step.StepText)
                || !string.IsNullOrWhiteSpace(step.Designation)
                || step.HasResource;
        }
    }
}
