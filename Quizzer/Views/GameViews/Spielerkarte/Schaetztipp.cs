using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using System.Windows;
using System.Windows.Media;
using static LocalBuzzer.Service.Base.States.BuzzerInputState;

namespace Quizzer.Views.GameViews.Spielerkarte
{
    /// <summary>
    /// Der eingetippte Text auf der Spielerkarte; bei einer Schaetzfrage dazu der Abstand zum Sollwert und ob dieser Spieler am
    /// naechsten dran liegt.
    /// </summary>
    public sealed class Schaetztipp : UcViewModelBase
    {
        private readonly Func<GameGridCoordinate?> zelle;
        private readonly Func<InputResult?> eingabe;

        internal Schaetztipp(Func<GameGridCoordinate?> zelle, Func<InputResult?> eingabe)
        {
            this.zelle = zelle;
            this.eingabe = eingabe;
        }

        /// <summary>Die Auswertung dieses Tipps - Abstand und ob er gewonnen hat.</summary>
        public AppreciateGuess? Auswertung
        {
            get => field;
            set
            {
                field = value;
                OnPropertyChanged();
                Melde();
            }
        }

        /// <summary>Ob dieser Spieler ueberhaupt etwas eingetippt hat.</summary>
        public Visibility Sichtbarkeit => eingabe() != null ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>Der Tipp, wie der Spieler ihn eingegeben hat.</summary>
        public string Text => Eingabewertung.Anzeige(zelle()?.QuestionBase, eingabe()?.Value);

        public string Titel => zelle()?.QuestionBase is AppreciateQestion ? "Geschätzt" : "Antwort";

        /// <summary>Was die Auswertung zu diesem Tipp sagt: Abstand, passt oder nicht lesbar.</summary>
        public string Abstandstext => Eingabewertung.Urteilssatz(zelle()?.QuestionBase, Auswertung);

        /// <summary>Ob dieser Spieler am naechsten dran liegt.</summary>
        public bool IstAmNaechsten => Auswertung?.IsWinner ?? false;

        /// <summary>Hebt den naechstliegenden Tipp hervor.</summary>
        public Brush Hintergrund => IstAmNaechsten ? Brushes.DarkGreen : Brushes.Transparent;

        /// <summary>Eingabe oder Auswertung haben gewechselt.</summary>
        internal void Melde()
        {
            OnPropertyChanged(nameof(Sichtbarkeit));
            OnPropertyChanged(nameof(Titel));
            OnPropertyChanged(nameof(Text));
            OnPropertyChanged(nameof(Abstandstext));
            OnPropertyChanged(nameof(IstAmNaechsten));
            OnPropertyChanged(nameof(Hintergrund));
        }
    }
}
