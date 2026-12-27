using Quizzer.Base;
using Quizzer.DataModels.Questions.Sonderregeln;
using System.Windows.Input;
using System.Windows.Media;

namespace Quizzer.Views.GameViews.Sub
{
    /// <summary>
    /// M11 „leichtere Vergabe von Punkten": jede Karte hat eine Nummer (Strg+1 … Strg+9), die
    /// gewaehlte Karte einen goldenen Rahmen, und die Werte fuer richtig/falsch stehen schon vor
    /// dem Klick fest.
    /// </summary>
    public partial class PlayerResultContext
    {
        private bool isSelected;

        private static readonly Brush Normalrahmen = Freeze(new SolidColorBrush(Color.FromRgb(0x33, 0x33, 0x33)));
        private static readonly Brush Auswahlrahmen = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0xC1, 0x07)));

        private static Brush Freeze(SolidColorBrush brush)
        {
            brush.Freeze();
            return brush;
        }

        /// <summary>1-basiert, wie die Taste, mit der man die Karte waehlt.</summary>
        public int CardNumber { get; set; }

        public string CardLabel => CardNumber is > 0 and < 10 ? $"{CardNumber} · {Player?.Designation}" : Player?.Designation ?? string.Empty;

        /// <summary>Der Anzeigename unter der Bezeichnung - nur, wenn er etwas anderes sagt.</summary>
        public string CardSubLabel => Player is { } spieler && spieler.DisplayName != spieler.Designation ? spieler.DisplayName : string.Empty;

        public bool IsSelected
        {
            get => isSelected;
            set
            {
                if (isSelected == value)
                    return;

                isSelected = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(SelectionBorderBrush));
            }
        }

        public Brush SelectionBorderBrush => IsSelected ? Auswahlrahmen : Normalrahmen;

        /// <summary>Was „richtig" gerade bringt - dieselbe Rechnung wie beim Klick, mit Sonderregel und Joker.</summary>
        public int PreviewRightPoints => Regelwert(RatingKind.Right, GetCurrentPoints()) ?? GetCurrentPoints();

        /// <summary>Was „falsch" kostet (negativ).</summary>
        public int PreviewWrongPoints => Regelwert(RatingKind.Wrong, Minuswert) ?? KappeMinus(Minuswert);

        private int Minuswert => -(Coordinate?.CurrentMinusPoints ?? 0);

        private int? Regelwert(RatingKind bewertung, int grundwert)
            => Player == null ? null : CurrentQuestionViewModel?.Regeln.Vorschau(this, bewertung, grundwert);

        /// <summary>
        /// Falsch geantwortet, aber noch nicht so bewertet - und es kostete etwas. Nicht an einer Teamregel, dort zählt das Team, und
        /// nicht nach „Ohne Wertung": das war eine Entscheidung.
        /// </summary>
        internal bool FalschUndOffen => Antworten.LiegtFalsch && !ohneWertungVonHand && (suggestion == ScoreSuggestion.None || regelKorrektur)
            && PreviewWrongPoints != 0 && CurrentQuestionViewModel?.Regeln.Team.Regel == null;

        /// <summary>Ob „falsch" an dieser Zelle sperrt, statt Minuspunkte zu kosten.</summary>
        internal bool WirdGesperrt => CurrentQuestionViewModel?.Sperre.Wirkung.Length > 0;

        /// <summary>Unter dem Knopf „Falsch": was er bewirkt.</summary>
        public string FalschTooltip => CurrentQuestionViewModel?.Sperre.Wirkung is { Length: > 0 } wirkung
            ? $"Zieht keine Punkte ab, sondern {wirkung}. Freigeben lässt sich jederzeit im Fragefenster."
            : "Zieht die Minuspunkte der Zelle ab.";

        private RelayCommand? selectThisCommand;

        public ICommand SelectThisCommand => selectThisCommand ??= new RelayCommand(_ => PlayersResultViewModel?.Select(this));

        /// <summary>Nach jedem Hinweis aendert sich der Wert - die Vorschau muss nachziehen.</summary>
        public void RefreshPreview()
        {
            OnPropertyChanged(nameof(PreviewRightPoints));
            OnPropertyChanged(nameof(PreviewWrongPoints));
            OnPropertyChanged(nameof(FalschTooltip));
        }
    }
}
