using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.Views.GameViews.QuestionViews.Typed;
using Quizzer.Views.StaticRessources;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Quizzer.Views.GameViews.QuestionViews
{
    public partial class QuestionStepViewContext : UcViewModelBase
    {
        private CurrentQuestionViewModel owner = null!;

        public CurrentQuestionViewModel Owner
        {
            get => owner;
            set
            {
                if (ReferenceEquals(owner, value))
                    return;

                owner = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(Question));
                OnPropertyChanged(nameof(AllSteps));
                OnPropertyChanged(nameof(LayoutReferenceSteps));
                OnPropertyChanged(nameof(MaxDisplayStepCount));

                NotifyDisplayStepLayoutChanged();
            }
        }

        private QuestionStepResource? step;

        public QuestionStepResource? Step
        {
            get => step;
            set
            {
                step = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasStepTextVisibility));
                OnPropertyChanged(nameof(HasResourceVisibility));

                OnPropertyChanged(nameof(FinishColumnColumnWidthFinishStep));
                OnPropertyChanged(nameof(FinishColumnColumnWidthSteps));

                OnPropertyChanged(nameof(HatSchrittinhalt));
                OnPropertyChanged(nameof(AufloesungstextVisibility));

                OnPropertyChanged(nameof(PreviousSteps));
                OnPropertyChanged(nameof(NextSteps));

                OnPropertyChanged(nameof(TextForgroundBrush));

                RaiseAppreciateChanged();

                NotifyDisplayStepLayoutChanged();
            }
        }

        public bool IsMasterView
        {
            get => field;
            set
            {
                if (field == value)
                    return;

                field = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(MasterViewVisibility));
                OnPropertyChanged(nameof(FillAvailableVisibility));
                OnPropertyChanged(nameof(EmbeddedScaledVisibility));

                RaiseAppreciateChanged();

                NotifyDisplayStepLayoutChanged();
            }
        } = false;


        public Brush TextForgroundBrush => Step?.IsResult == true ? Brushes.Wheat : Brushes.WhiteSmoke;

        public Visibility FillAvailableVisibility =>
            IsMasterView ? Visibility.Collapsed : Visibility.Visible;

        public Visibility EmbeddedScaledVisibility =>
            IsMasterView ? Visibility.Visible : Visibility.Collapsed;

        public Visibility MasterViewVisibility =>
            IsMasterView ? Visibility.Visible : Visibility.Collapsed;

        public bool HasStepText =>
            !string.IsNullOrWhiteSpace(Step?.StepText);

        public Visibility HasStepTextVisibility =>
            HasStepText ? Visibility.Visible : Visibility.Collapsed;

        public bool HasResource =>
            Step != null &&
            Step.ResourceTyp != ResourceType.None &&
            !string.IsNullOrWhiteSpace(Step.ResourceFileName);

        public Visibility HasResourceVisibility =>
            HasResource ? Visibility.Visible : Visibility.Collapsed;


        public GridLength FinishColumnColumnWidthSteps
        {
            get
            {
                if (SeitenspalteItem != null)
                    return new GridLength(1, GridUnitType.Star);

                return new GridLength(1, GridUnitType.Star);    
            }
        }

        public GridLength FinishColumnColumnWidthFinishStep
        {
            get
            {
                if (SeitenspalteItem != null)
                    return new GridLength(1, GridUnitType.Star);

                return new GridLength(0);
            }
        }


        public Visibility DesignationVisibility =>
            string.IsNullOrWhiteSpace(Step?.Designation)
                ? Visibility.Collapsed
                : Visibility.Visible;

        public string ResourceRootFolder => Settings.ResourceRootFolder;
        public string AudioPlaceholderFile => ThemeBrushes.Current.AudioPlatzhalterPfad;
        public string VideoPlaceholderFile => ThemeBrushes.Current.VideoPlatzhalterPfad;

        public QuestionBase? Question => Owner?.Question;

        public QuestionStepResource[] AllSteps =>
            Owner?.QuestionOrderedSteps ?? [];

        /// <summary>
        /// Die Schritte, aus denen sich das Layout und die Punkteteilung ergeben - also die
        /// echten Inhaltsschritte.
        /// <para>
        /// <b>Der Fragebildschirm gehoert ausdruecklich nicht dazu.</b> Er ist ergaenzt und
        /// traegt keinen Inhalt; zaehlte er mit, verschoebe sich der Punkteabzug je Hinweis bei
        /// der Eigenschaftsfrage.
        /// </para>
        /// </summary>
        public QuestionStepResource[] LayoutReferenceSteps =>
            AllSteps
                .Where(s => !s.IsStart && !s.IsFinish && !s.IsQuestionOnly)
                .OrderBy(s => s.SequenceNumber)
                .ToArray();

        public int MaxDisplayStepCount =>
            LayoutReferenceSteps.Length <= 0
                ? 1
                : LayoutReferenceSteps.Length;

        public QuestionStepResource[] PreviousSteps =>
            Step == null
                ? []
                : Owner.QuestionOrderedSteps
                    .Where(s => s.SequenceNumber < Step.SequenceNumber
                                && !s.IsStart && !s.IsFinish && !s.IsQuestionOnly)
                    .OrderBy(s => s.SequenceNumber)
                    .ToArray();

        public int PreviousStepsCount => PreviousSteps.Length;

        public QuestionStepResource[] NextSteps =>
            Step == null
                ? []
                : Owner.QuestionOrderedSteps
                    .Where(s => s.SequenceNumber > Step.SequenceNumber
                                && !s.IsStart && !s.IsFinish && !s.IsQuestionOnly)
                    .OrderBy(s => s.SequenceNumber)
                    .ToArray();

        public QuestionType QuestionType => Question?.Typ ?? default;

        private StepDisplayItem[] displaySteps = [];

        public StepDisplayItem[] DisplaySteps
        {
            get => displaySteps;
            private set
            {
                displaySteps = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(DisplayStepCount));
                OnPropertyChanged(nameof(ZuordnungBegriffe));
                OnPropertyChanged(nameof(ZuordnungVisibility));
            }
        }

        private void RebuildDisplaySteps()
        {
            var gemischt = LayoutReferenceSteps;

            if (gemischt.Length == 0)
            {
                DisplaySteps = [];
                return;
            }

            int currentSequence = Step?.SequenceNumber ?? int.MinValue;

            DisplaySteps = Kachelfolge(gemischt)
                .Select((s, platz) => new StepDisplayItem(
                    this,
                    s,
                    s.SequenceNumber <= currentSequence)
                {
                    WandertVon = WegInFeldern(Array.IndexOf(gemischt, s), platz),
                })
                .ToArray();
        }

        public StepDisplayLayoutMode DisplayLayoutMode
        {
            get => field;
            set
            {
                if (field == value)
                    return;

                field = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(VerticalLayoutVisibility));
                OnPropertyChanged(nameof(HorizontalLayoutVisibility));
                OnPropertyChanged(nameof(GridLayoutVisibility));
                OnPropertyChanged(nameof(DisplayGridColumns));
                OnPropertyChanged(nameof(DisplayGridRows));
                OnPropertyChanged(nameof(VerticalLayoutRows));
                OnPropertyChanged(nameof(VerticalLayoutColumns));
                OnPropertyChanged(nameof(HorizontalLayoutRows));
                OnPropertyChanged(nameof(HorizontalLayoutColumns));
            }
        } = StepDisplayLayoutMode.Grid;

        public Visibility VerticalLayoutVisibility =>
            DisplayLayoutMode == StepDisplayLayoutMode.Vertical
                ? Visibility.Visible
                : Visibility.Collapsed;

        public Visibility HorizontalLayoutVisibility =>
            DisplayLayoutMode == StepDisplayLayoutMode.Horizontal
                ? Visibility.Visible
                : Visibility.Collapsed;

        public Visibility GridLayoutVisibility =>
            DisplayLayoutMode == StepDisplayLayoutMode.Grid
                ? Visibility.Visible
                : Visibility.Collapsed;

        public int DisplayStepCount => DisplaySteps.Length;

        public int VerticalLayoutRows => MaxDisplayStepCount;
        public int VerticalLayoutColumns => 1;

        public int HorizontalLayoutRows => 1;
        public int HorizontalLayoutColumns => MaxDisplayStepCount;

        /// <summary>
        /// Reiner Text steht besser in breiten Kacheln - bis drei Antworten untereinander, sonst zweispaltig. Mit Medien
        /// möglichst quadratisch, drei nebeneinander: vier Felder für drei Antworten sähen aus, als fehlte eine.
        /// </summary>
        public int DisplayGridColumns
        {
            get
            {
                var count = MaxDisplayStepCount;

                if (LayoutReferenceSteps.Any(s => s.HasResource))
                    return count <= 3 ? count : (int)System.Math.Ceiling(System.Math.Sqrt(count));

                return count <= 3 ? 1 : count <= 8 ? 2 : (int)System.Math.Ceiling(System.Math.Sqrt(count));
            }
        }

        public int DisplayGridRows
        {
            get
            {
                var count = MaxDisplayStepCount;
                var cols = DisplayGridColumns;

                if (count <= 0 || cols <= 0)
                    return 1;

                return (int)System.Math.Ceiling((double)count / cols);
            }
        }

        public QuestionStepResource? FinishStep =>
              Owner?.QuestionOrderedSteps?
               .FirstOrDefault(s => s.IsFinish);

        public StepDisplayItem? FinishDisplayItem =>
            FinishStep == null
                ? null
                : new StepDisplayItem(this, FinishStep, true);

        private void NotifyDisplayStepLayoutChanged()
        {
            OnPropertyChanged(nameof(LayoutReferenceSteps));
            OnPropertyChanged(nameof(MaxDisplayStepCount));

            RebuildDisplaySteps();

            OnPropertyChanged(nameof(VerticalLayoutRows));
            OnPropertyChanged(nameof(VerticalLayoutColumns));
            OnPropertyChanged(nameof(HorizontalLayoutRows));
            OnPropertyChanged(nameof(HorizontalLayoutColumns));
            OnPropertyChanged(nameof(DisplayGridColumns));
            OnPropertyChanged(nameof(DisplayGridRows));

            OnPropertyChanged(nameof(VerticalLayoutVisibility));
            OnPropertyChanged(nameof(HorizontalLayoutVisibility));
            OnPropertyChanged(nameof(GridLayoutVisibility));

            OnPropertyChanged(nameof(FinishStep));
            OnPropertyChanged(nameof(FinishDisplayItem));
            OnPropertyChanged(nameof(SeitenspalteItem));
            OnPropertyChanged(nameof(SeitenspalteVisibility));
            OnPropertyChanged(nameof(AbschlussBannerVisibility));
        }

        public static QuestionStepViewContext CloneForDifferentView(QuestionStepViewContext original, bool isMasterView, StepDisplayLayoutMode layoutMode)
        {
            return new QuestionStepViewContext
            {
                Owner = original.Owner,
                Step = original.Step,
                IsMasterView = isMasterView,
                DisplayLayoutMode = layoutMode
            };
        }
    }
}