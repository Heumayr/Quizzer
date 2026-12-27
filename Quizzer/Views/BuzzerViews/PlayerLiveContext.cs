using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using System.Windows;
using System.Windows.Media;

namespace Quizzer.Views.BuzzerViews
{
    /// <summary>
    /// Was der Spielleiter waehrend einer laufenden Runde ueber einen Mitspieler sehen muss:
    /// ob dessen Telefon verbunden ist und was er abgegeben hat.
    /// <para>
    /// Bis hierher stand das erst im Ergebnisfenster - also erst, wenn die Runde schon zu war.
    /// Waehrend der Runde war nicht zu erkennen, auf wen man noch wartet.
    /// </para>
    /// </summary>
    public class PlayerLiveContext : ViewCommonBase
    {
        public PlayerLiveContext(Player player)
        {
            Player = player;
        }

        public Player Player { get; }

        public Guid PlayerId => Player.Id;

        public string DisplayName => Player.CalculatedDisplayName;

        public bool IsConnected => Player.ConnectionState == PlayerConnection.Connected;

        /// <summary>Was der Spieler abgegeben hat, im Klartext; leer, solange nichts kam.</summary>
        public string AnswerText
        {
            get => field;
            private set
            {
                if (field == value)
                    return;

                field = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasAnswered));
                MeldeStatus();
            }
        } = string.Empty;

        public bool HasAnswered => !string.IsNullOrWhiteSpace(AnswerText);

        /// <summary>Eine geheime Abgabe heißt selbst nur „abgegeben“ - das steht dann schon daneben als Stand.</summary>
        public Visibility AnswerVisibility =>
            HasAnswered && AnswerText != StatusText ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>Der Spieler hat als Erster gebuzzert.</summary>
        public bool IsWinner
        {
            get => field;
            private set
            {
                if (field == value)
                    return;

                field = value;
                OnPropertyChanged();
                MeldeStatus();
            }
        }

        /// <summary>Wie viel später als der Gewinner er gebuzzert hat (M82); <c>null</c>, solange er nicht gedrückt hat.</summary>
        public TimeSpan? Behind
        {
            get => field;
            private set
            {
                if (field == value)
                    return;

                field = value;
                OnPropertyChanged();
                MeldeStatus();
            }
        }

        /// <summary>Setzt nach einer falschen Antwort aus (Spielmodus „Sperre statt Minuspunkte").</summary>
        public bool IsLocked
        {
            get => field;
            private set
            {
                if (field == value)
                    return;

                field = value;
                OnPropertyChanged();
                MeldeStatus();
            }
        }

        /// <summary>Eine Regel lässt nur andere antworten (Experte, Auktion, Allianz, „Top 10", Joker).</summary>
        public bool NichtDran
        {
            get => field;
            private set
            {
                if (field == value)
                    return;

                field = value;
                OnPropertyChanged();
                MeldeStatus();
            }
        }

        /// <summary>
        /// Ein Wort statt einer blossen Farbe - ein farbiger Punkt allein ist fuer einen Teil
        /// der Leute keine Meldung (Standards, Abschnitt Bedienbarkeit).
        /// </summary>
        public string StatusText
        {
            get
            {
                if (!IsConnected)
                    return "nicht verbunden";

                if (IsWinner)
                    return "gebuzzert";

                if (IsLocked)
                    return "gesperrt";

                if (Behind is { } abstand)
                    return $"{abstand.TotalSeconds:0.00} s dahinter";

                if (HasAnswered)
                    return "abgegeben";

                return NichtDran ? "nicht dran" : "wartet";
            }
        }

        public Brush StatusBrush
        {
            get
            {
                if (!IsConnected)
                    return Brushes.DarkGray;

                if (IsWinner)
                    return Brushes.Gold;

                if (IsLocked)
                    return Brushes.Salmon;

                if (Behind != null)
                    return Brushes.LightSkyBlue;

                if (HasAnswered)
                    return Brushes.LightGreen;

                return NichtDran ? Brushes.DarkGray : Brushes.Wheat;
            }
        }

        public void SetAnswer(string answer) => AnswerText = answer ?? string.Empty;

        public void SetWinner(bool isWinner) => IsWinner = isWinner;

        public void SetBehind(TimeSpan behind) => Behind = behind;

        public void SetLocked(bool isLocked) => IsLocked = isLocked;

        public void SetNichtDran(bool nichtDran) => NichtDran = nichtDran;

        /// <summary>Neue Runde: Abgabe und Buzzer-Ausgang fallen weg, die Verbindung bleibt.</summary>
        public void ClearRound()
        {
            AnswerText = string.Empty;
            IsWinner = false;
            Behind = null;
        }

        public void RaiseConnectionChanged()
        {
            OnPropertyChanged(nameof(IsConnected));
            MeldeStatus();
        }

        private void MeldeStatus()
        {
            OnPropertyChanged(nameof(StatusText));
            OnPropertyChanged(nameof(StatusBrush));
            OnPropertyChanged(nameof(AnswerVisibility));
        }
    }
}
