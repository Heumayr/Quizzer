using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.Views.GameViews.Spielerkarte;
using Quizzer.Views.StaticRessources;
using System.IO;
using System.Windows.Input;
using System.Windows.Media;

namespace Quizzer.Views.GameViews.Sub
{
    public partial class PlayerResultContext : UcViewModelBase
    {
        public enum ScoreSuggestion
        {
            None,
            Right,
            Wrong,
            Correction
        }

        private Player? currentBuzzerWinner;
        private Player player = null!;
        private ScoreSuggestion suggestion;
        private QuestionResult result = null!;

        public PlayersResultViewModel PlayersResultViewModel { get; set; } = null!;
        public CurrentQuestionViewModel CurrentQuestionViewModel { get; set; } = null!;

        public GameGridCoordinate? Coordinate => PlayersResultViewModel?.Coordinate;

        public Player Player
        {
            get => player;
            set
            {
                player = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(PlayerImagePath));
            }
        }

        public QuestionResult Result
        {
            get => result;
            set
            {
                result = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ActualScore));
            }
        }

        public Player? CurrentBuzzerWinner
        {
            get => currentBuzzerWinner;
            set
            {
                currentBuzzerWinner = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsBuzzerWinner));
                OnPropertyChanged(nameof(BackgroundBrush));
            }
        }

        public bool IsBuzzerWinner => CurrentBuzzerWinner != null && Player.Id == CurrentBuzzerWinner.Id;

        public string PlayerImagePath => string.IsNullOrEmpty(Player?.UserPictureFileName) ? ThemeBrushes.Current.SpielerPlatzhalterPfad : Path.Combine(Settings.FilePathQuizzer, Player.UserPictureFileName);

        public Brush BackgroundBrush => GetBackgroundBrush();

        private Brush GetBackgroundBrush()
        {
            if (IsBuzzerWinner)
                return Brushes.DarkGreen;

            return Brushes.Black;
        }

        public ScoreSuggestion Suggestion
        {
            get => suggestion;
            set
            {
                suggestion = value;
                Grund = null;
                OnPropertyChanged();

                CurrentScoreManipulation = suggestion switch
                {
                    ScoreSuggestion.Right => GetCurrentPoints(),
                    ScoreSuggestion.Wrong => KappeMinus(Coordinate?.CurrentMinusPoints * -1 ?? 0),
                    _ => 0,
                };
                WendeSonderregelAufBewertungAn(suggestion);

                CorrectAnswered = KorrektNach(value);
                CurrentQuestionViewModel?.Sperre.Bewertet(Player.Id, value, bucht);
                PlayersResultViewModel?.Falsche.Melde();

                OnPropertyChanged(nameof(CanNotEditManipulation));
                OnPropertyChanged(nameof(SuggestionText));
            }
        }

        /// <summary>
        /// Die gesetzte Bewertung im Klartext.
        /// <para>
        /// Bis 2026-09-06 sahen die vier Knoepfe immer gleich aus, und welche Bewertung galt,
        /// musste der Spielleiter aus einer Zahl in einem 50 Bildpunkte breiten Feld
        /// zurueckrechnen. Bei fuenf Karten nebeneinander geht das nicht.
        /// </para>
        /// </summary>
        public string SuggestionText => Suggestion switch
        {
            ScoreSuggestion.Right => $"Bewertung: richtig, +{CurrentScoreManipulation}{GrundText}",
            ScoreSuggestion.Wrong => $"Bewertung: falsch, {FalschText}{GrundText}",
            ScoreSuggestion.Correction => $"Bewertung: eigener Wert, {CurrentScoreManipulation}{GrundText}",
            _ => "Noch nicht bewertet",
        };

        /// <summary>Was „falsch" bewirkt: die Punkte, im Sperrmodus die Sperre - und beides, wo eine Regel trotzdem Punkte bewegt.</summary>
        private string FalschText
        {
            get
            {
                var wirkung = CurrentQuestionViewModel?.Sperre.Wirkung ?? string.Empty;

                return wirkung.Length == 0 ? CurrentScoreManipulation.ToString()
                    : CurrentScoreManipulation == 0 ? wirkung
                    : $"{CurrentScoreManipulation}, {wirkung}";
            }
        }

        private int GetCurrentPoints() => Hinweispunkte.PunkteJetzt(Coordinate, CurrentQuestionViewModel);

        public bool CanNotEditManipulation => Suggestion != ScoreSuggestion.Correction;

        public void SetManipulationToResult()
        {
            switch (Suggestion)
            {
                // Eine Sonderregel (M35 C3) kann das Vorzeichen drehen (Wette verloren, Auktion bezahlt): das
                // geht als Korrektur ein, gezaehlt wird trotzdem richtig bzw. falsch.
                case ScoreSuggestion.Right:
                    if (CurrentScoreManipulation < 0 && Grund == null) throw new Exception("Invalid positiv score");
                    if (CurrentScoreManipulation < 0) Result.Correction += CurrentScoreManipulation;
                    else Result.Score += CurrentScoreManipulation;
                    Result.RightCount++;
                    break;

                case ScoreSuggestion.Wrong:
                    if (CurrentScoreManipulation > 0 && Grund == null) throw new Exception("Invalid negativ score");
                    Result.WrongCount++;
                    if (CurrentScoreManipulation > 0) Result.Correction += CurrentScoreManipulation;
                    else Result.MinusScore += CurrentScoreManipulation * -1;
                    break;

                case ScoreSuggestion.Correction:
                    Result.CorrectionsCount++;
                    Result.Correction += CurrentScoreManipulation;
                    break;
            }

            if (Suggestion != ScoreSuggestion.None)
                Antworten.Gebucht();

            bucht = true;
            Suggestion = ScoreSuggestion.None;
            bucht = false;
            OnPropertyChanged(nameof(ActualScore));
        }

        public void RefreshUIOnModelSave()
        {
            OnPropertyChanged(nameof(Result));
            OnPropertyChanged(nameof(CorrectAnswered));
            OnPropertyChanged(nameof(ActualScore));
            OnPropertyChanged(nameof(CurrentScoreManipulation));
            OnPropertyChanged(nameof(NewScore));
        }

        public int CurrentScoreManipulation
        {
            get
            {
                return field;
            }
            set
            {
                field = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(SuggestionText));

                NewScore = Result.FinalScore + value;
            }
        }

        public int NewScore
        {
            get
            {
                return field;
            }
            set
            {
                field = value;
                OnPropertyChanged();
            }
        }

        public bool CorrectAnswered
        {
            get
            {
                return Result.CorrectAnswered;
            }
            set
            {
                Result.CorrectAnswered = value;
                OnPropertyChanged();
            }
        }

        public int ActualScore
        {
            get
            {
                return Result?.FinalScore ?? 0;
            }
        }

        private RelayCommand? rightSuggestionCommand;
        public ICommand RightSuggestionCommand => rightSuggestionCommand ??= new RelayCommand(RightSuggestion);

        private void RightSuggestion(object? commandParameter)
        {
            Suggestion = ScoreSuggestion.Right;
        }

        private RelayCommand? wrongSuggestionCommand;
        public ICommand WrongSuggestionCommand => wrongSuggestionCommand ??= new RelayCommand(WrongSuggestion);

        private void WrongSuggestion(object? commandParameter)
        {
            Suggestion = ScoreSuggestion.Wrong;
        }

        private RelayCommand? noneSuggestionCommand;
        public ICommand NoneSuggestionCommand => noneSuggestionCommand ??= new RelayCommand(NoneSuggestion);

        private void NoneSuggestion(object? commandParameter)
        {
            SetzeOhneWertungVonHand(); // R4-5
        }

        private RelayCommand? correctionSuggestionCommand;
        public ICommand CorrectionSuggestionCommand => correctionSuggestionCommand ??= new RelayCommand(CorrectionSuggestion);

        private void CorrectionSuggestion(object? commandParameter)
        {
            Suggestion = ScoreSuggestion.Correction;
        }
    }
}
