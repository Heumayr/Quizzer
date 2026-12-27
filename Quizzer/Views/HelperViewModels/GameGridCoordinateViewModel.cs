using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.Extentions;
using Quizzer.Views.HelperViewModels;
using Quizzer.Views.StaticRessources;
using System;
using System.ComponentModel;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Quizzer.ViewModels
{
    public class GameGridCoordinateViewModel : ViewModelBase
    {
        private CellView _cellView = CellView.PlayField;

        public HeaderEntryViewModel? ColumnHeader { get; set; }
        public HeaderEntryViewModel? RowHeader { get; set; }

        public CellView CellView
        {
            get => _cellView;
            set
            {
                if (_cellView == value) return;
                _cellView = value;
                OnPropertyChanged(nameof(CellView));

                OnPropertyChanged(nameof(DifficultyDisplay));
                OnPropertyChanged(nameof(PointsDisplay));
                OnPropertyChanged(nameof(DisplayCoords));
                OnPropertyChanged(nameof(DisplayCoordsFull));

                OnPropertyChanged(nameof(DisplayText));
            }
        }

        public string DisplayText => CellView switch
        {
            CellView.Build => _coordinate.DisplayBuild,
            CellView.Master => _coordinate.DisplayMaster,
            _ => _coordinate.DisplayPlay
        };

        private GameGridCoordinate _coordinate;

        private INotifyPropertyChanged? _questionNotify;

        public GameGridCoordinateViewModel(GameGridCoordinate coordinate)
        {
            _coordinate = coordinate ?? throw new ArgumentNullException(nameof(coordinate));
            HookQuestion(_coordinate.QuestionBase);
        }

        public GameGridCoordinate Coordinate
        {
            get => _coordinate;
            set
            {
                if (ReferenceEquals(_coordinate, value) || value is null) return;

                UnhookQuestion(_coordinate.QuestionBase);
                _coordinate = value;
                HookQuestion(_coordinate.QuestionBase);

                OnPropertyChanged(nameof(Coordinate));
                RaiseAllPropertiesChanged();
            }
        }

        public int GridRow => Y + 1;
        public int GridColumn => X + 1;

        /// <summary>
        /// Wann die Zelle am Beamer hereinkommt, in Millisekunden: diagonal von links oben. Gedeckelt - auch ein großes
        /// Raster steht nach gut einer halben Sekunde, denn der Blick sucht die nächste Frage.
        /// </summary>
        public int AuftrittVersatz => Math.Clamp((X + Y) * 40, 0, 360);

        public int X
        {
            get => _coordinate.X;
            set
            {
                if (_coordinate.X == value) return;
                _coordinate.X = value;
                OnPropertyChanged(nameof(X));
                OnPropertyChanged(nameof(GridColumn));
                OnPropertyChanged(nameof(DisplayCoords));
            }
        }

        public int Y
        {
            get => _coordinate.Y;
            set
            {
                if (_coordinate.Y == value) return;
                _coordinate.Y = value;
                OnPropertyChanged(nameof(Y));
                OnPropertyChanged(nameof(GridRow));
                OnPropertyChanged(nameof(DisplayCoords));
            }
        }

        public int Z
        {
            get => _coordinate.Z;
            set
            {
                if (_coordinate.Z == value) return;
                _coordinate.Z = value;
                OnPropertyChanged(nameof(Z));
                OnPropertyChanged(nameof(DisplayCoords));
            }
        }

        public int Phase
        {
            get => _coordinate.Phase;
            set
            {
                if (_coordinate.Phase == value) return;
                _coordinate.Phase = value;
                OnPropertyChanged(nameof(Phase));
            }
        }

        public Guid? QuestionsId
        {
            get => _coordinate.QuestionBaseId;
            set
            {
                if (_coordinate.QuestionBaseId == value) return;
                _coordinate.QuestionBaseId = value;
                OnPropertyChanged(nameof(QuestionsId));
            }
        }

        public bool IsDone
        {
            get => _coordinate.IsDone;
            set
            {
                if (_coordinate.IsDone == value) return;
                _coordinate.IsDone = value;
                OnPropertyChanged(nameof(IsDone));
                OnPropertyChanged(nameof(IsDoneBrush));
                OnPropertyChanged(nameof(IsDoneTextBrush));
                OnPropertyChanged(nameof(WinnerEntries));
                OnPropertyChanged(nameof(PlayerGridColums));
                OnPropertyChanged(nameof(HasWinners));
                OnPropertyChanged(nameof(ShowWinners));
                OnPropertyChanged(nameof(ShowFailed));
                OnPropertyChanged(nameof(ShowDefaultContent));
            }
        }

        public WinnerDisplayItem[] WinnerEntries =>
                Coordinate.QuestionResults
                .Where(r => HatGewonnen(r) && r.Player != null)
                .Select(r => new WinnerDisplayItem(r.Player))
                .ToArray();

        /// <summary>
        /// Manche Minispiele verteilen Punkte, ohne dass jemand „richtig“ liegt (Räuber und Wächter, Teilen oder Nehmen). Dort
        /// zählt, wer etwas bekommen hat (M82).
        /// </summary>
        private bool HatGewonnen(QuestionResult ergebnis)
            => ergebnis.CorrectAnswered || Question is MinigameQuestion && ergebnis.FinalScore > 0;

        /// <summary>Steht in einer gespielten Zelle ohne Gewinner. Ein Minispiel lässt sich nicht „lösen“.</summary>
        public string OhneGewinnerText => Question is MinigameQuestion ? "Gespielt" : "Nicht gelöst";

        public int PlayerGridColums => WinnerEntries.Length <= 0
            ? 1
            : (int)Math.Ceiling(Math.Sqrt(WinnerEntries.Length));

        public bool HasWinners => WinnerEntries.Length > 0;

        public bool ShowWinners => IsDone && HasWinners;

        public bool ShowFailed => IsDone && !HasWinners;

        public bool ShowDefaultContent => !IsDone;

        public Brush IsDoneBrush => IsDone ? ThemeBrushes.Current.ZelleGespielt : ThemeBrushes.Current.Zelle;
        public Brush HoverBrush => ThemeBrushes.Current.ZelleHover;
        public Brush IsDoneTextBrush => IsDone ? Brushes.Wheat : Brushes.WhiteSmoke;

        public QuestionBase? Question
        {
            get => _coordinate.QuestionBase;
            set
            {
                if (ReferenceEquals(_coordinate.QuestionBase, value)) return;

                UnhookQuestion(_coordinate.QuestionBase);
                _coordinate.QuestionBase = value;
                _coordinate.CalculateAndSetCurrentPoints();
                HookQuestion(_coordinate.QuestionBase);

                OnPropertyChanged(nameof(Question));
                OnPropertyChanged(nameof(DisplayCoords));
                OnPropertyChanged(nameof(DisplayText));
                OnPropertyChanged(nameof(PunkteImAufbau));
            }
        }

        public string DisplayCoords => _coordinate.DisplyCoords;

        public string DisplayCoordsFull => $"{ColumnHeader?.TextShort ?? "-"}/{RowHeader?.TextShort ?? "-"}";

        public string DifficultyDisplay => _coordinate.QuestionBase?.Difficulty.DescriptionOrString() ?? string.Empty;

        public string PointsDisplay => _coordinate?.PunkteText ?? string.Empty;

        /// <summary>Die Überschriften von Spalte und Zeile - leer, solange beide leer sind (M75, FP8).</summary>
        public string LageImAufbau
            => string.IsNullOrWhiteSpace(ColumnHeader?.TextShort) && string.IsNullOrWhiteSpace(RowHeader?.TextShort) ? string.Empty : DisplayCoordsFull;

        /// <summary>Eine leere Zelle hat keine Punkte - „0 / −0 Punkte" stand sonst auf jeder.</summary>
        public string PunkteImAufbau => _coordinate.QuestionBase == null ? string.Empty : PointsDisplay;

        // M35 C3: die Marke der Sonderregel. Spielleiter und Beamer teilen diese Instanz - welche Marke
        // gilt, sagt das Steuerelement (UcCellViewPlay.ZeigtVerdeckteRegeln), nicht CellView.
        public string SonderregelMarkeSpielleiter => DataModels.Questions.Sonderregeln.Sonderregelraster.MarkeSpielleiter(_coordinate);

        public string SonderregelMarkeBeamer => DataModels.Questions.Sonderregeln.Sonderregelraster.MarkeBeamer(_coordinate);

        public System.Windows.Visibility SonderregelSpielleiterVisibility
            => SonderregelMarkeSpielleiter.Length > 0 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;

        public System.Windows.Visibility SonderregelBeamerVisibility
            => SonderregelMarkeBeamer.Length > 0 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;

        /// <summary>
        /// Call this if you changed the underlying model outside this VM and want to refresh bindings.
        /// </summary>
        public void RefreshFromModel() => RaiseAllPropertiesChanged();

        private void RaiseAllPropertiesChanged()
        {
            // WPF treats string.Empty as "everything changed"
            OnPropertyChanged(string.Empty);
            OnPropertyChanged(nameof(IsDone));
            OnPropertyChanged(nameof(IsDoneBrush));
            OnPropertyChanged(nameof(IsDoneTextBrush));
            OnPropertyChanged(nameof(WinnerEntries));
            OnPropertyChanged(nameof(PlayerGridColums));
            OnPropertyChanged(nameof(HasWinners));
            OnPropertyChanged(nameof(ShowWinners));
            OnPropertyChanged(nameof(ShowFailed));
            OnPropertyChanged(nameof(ShowDefaultContent));
        }

        private void HookQuestion(QuestionBase? q)
        {
            if (q is INotifyPropertyChanged npc)
            {
                _questionNotify = npc;
                _questionNotify.PropertyChanged += Question_PropertyChanged;
            }
        }

        private void UnhookQuestion(QuestionBase? q)
        {
            if (_questionNotify != null)
            {
                _questionNotify.PropertyChanged -= Question_PropertyChanged;
                _questionNotify = null;
            }
        }

        private void Question_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            OnPropertyChanged(nameof(Question));

            OnPropertyChanged(nameof(DifficultyDisplay));
            OnPropertyChanged(nameof(PointsDisplay));
            OnPropertyChanged(nameof(PunkteImAufbau));
            OnPropertyChanged(nameof(DisplayCoords));

            OnPropertyChanged(nameof(DisplayText));
        }

        public override Task VMSaveAsync()
        {
            return Task.CompletedTask;
        }

        protected override Task OnloadAsync()
        {
            throw new NotImplementedException();
        }

        public void RefreshWinnerUI()
        {
            OnPropertyChanged(nameof(IsDone));
            OnPropertyChanged(nameof(IsDoneBrush));
            OnPropertyChanged(nameof(IsDoneTextBrush));
            OnPropertyChanged(nameof(WinnerEntries));
            OnPropertyChanged(nameof(PlayerGridColums));
            OnPropertyChanged(nameof(HasWinners));
            OnPropertyChanged(nameof(ShowWinners));
            OnPropertyChanged(nameof(ShowFailed));
            OnPropertyChanged(nameof(ShowDefaultContent));
        }
    }

    public class WinnerDisplayItem
    {
        public WinnerDisplayItem(Player player)
        {
            Player = player;
        }

        public Player Player { get; }

        public string DisplayName => string.IsNullOrEmpty(Player?.DisplayName)
            ? Player?.Designation ?? string.Empty
            : Player.DisplayName;

        public string PlayerImagePath => string.IsNullOrEmpty(Player?.UserPictureFileName)
            ? ThemeBrushes.Current.SpielerPlatzhalterPfad
            : Path.Combine(Settings.FilePathQuizzer, Player.UserPictureFileName);
    }
}