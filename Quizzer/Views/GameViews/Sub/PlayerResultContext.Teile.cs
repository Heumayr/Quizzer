using Quizzer.Views.GameViews.Spielerkarte;
using static LocalBuzzer.Service.Base.States.BuzzerInputState;
using static LocalBuzzer.Service.Base.States.BuzzerKeySelector;

namespace Quizzer.Views.GameViews.Sub
{
    /// <summary>
    /// Der Anschluss der Themen an die Spielerkarte (AP11): jedes ist eine eigene Klasse unter <c>Spielerkarte/</c>. Hier steht,
    /// wie es an der Karte hängt und was es von ihr braucht; die Karte selbst trägt die Bewertung.
    /// </summary>
    public partial class PlayerResultContext : IWertungskarte
    {
        private Antworttafel? antworten;
        private Schaetztipp? schaetztipp;
        private Minispielwertung? minispiel;

        /// <summary>Die Antwort des Spielers: Tasten und Satz.</summary>
        public Antworttafel Antworten => antworten ??= new Antworttafel(this);

        /// <summary>Was der Spieler eingetippt hat, und bei der Schätzfrage der Abstand.</summary>
        public Schaetztipp Schaetztipp => schaetztipp ??= new Schaetztipp(() => Coordinate, () => InputResult);

        /// <summary>Das Ergebnis eines Minispiels und sein Vorschlag.</summary>
        internal Minispielwertung Minispiel => minispiel ??= new Minispielwertung(this, Antworten);

        /// <summary>Messwert und Klaus für die Bestenliste.</summary>
        internal Bestwertmeldung Bestwert { get; } = new();

        public SelectionResult? SelectionResult
        {
            get => field;
            set
            {
                if (value != null && value.PlayerId != Player.Id)
                    throw new Exception("Invalid player for selection result");

                field = value;
                OnPropertyChanged();
                Antworten.Werte(value?.SelectedKeys);
            }
        }

        /// <summary>Was der Spieler eingetippt hat.</summary>
        public InputResult? InputResult
        {
            get => field;
            set
            {
                if (value != null && value.PlayerId != Player.Id)
                    throw new Exception("Invalid player for input result");

                field = value;
                OnPropertyChanged();
                Schaetztipp.Melde();
            }
        }

        /// <summary>Schreibt Rohwert und Klaus ans Ergebnis - vor <see cref="SetManipulationToResult"/>, das den Vorschlag abräumt.</summary>
        internal void SchreibeBestwerte(DateTimeOffset jetzt)
        {
            Bestwert.SchreibeMesswert(Result, Coordinate?.QuestionBase, jetzt);
            Result.Steals += Bestwertmeldung.Klaus(
                Suggestion == ScoreSuggestion.None ? null : Grund, Minispiel.LetzterVorschlag, regelVorschlag);
        }

        // --- IWertungskarte ---

        int IWertungskarte.FeldpunkteJetzt => GetCurrentPoints();

        void IWertungskarte.SchlageTeilwertVor(int punkte)
        {
            Suggestion = ScoreSuggestion.Correction;
            SetzeTeilwert(punkte);
        }

        bool IWertungskarte.SchlaegtFalschVor => CurrentQuestionViewModel?.Sperre.SchlaegtFalschVor == true;

        void IWertungskarte.WerteMinispiel() => PlayersResultViewModel?.WerteMinispiel();
    }
}
