using Quizzer.Views.GameViews.Sonderregeln;
using Quizzer.Views.GameViews.Sub;

namespace Quizzer.Views.GameViews
{
    /// <summary>
    /// Der Anschluss des Joker-Teils an das Fragefenster (AP11): der Ablauf steht in <see cref="JokerSteuerung"/>, hier nur,
    /// was er vom Fenster braucht.
    /// </summary>
    public partial class CurrentQuestionViewModel : IJokerFenster
    {
        private JokerSteuerung? joker;

        /// <summary>Die Joker an dieser Frage: Runde davor, Wirkung, Sperre aufheben.</summary>
        public JokerSteuerung Joker => joker ??= new JokerSteuerung(this);

        private PublikumSteuerung? publikum;

        /// <summary>Die Abstimmung der Zuschauer an dieser Frage (E07).</summary>
        internal PublikumSteuerung Publikum => publikum ??= new PublikumSteuerung(() => BuzzerControlsViewModel);

        PublikumSteuerung IJokerFenster.Publikum => Publikum;

        IEnumerable<PlayerResultContext> IJokerFenster.Karten => Karten;

        bool IJokerFenster.IstTeamregel => Teamregel?.Profil.IstTeamregel == true;

        bool IJokerFenster.IstGewertet => IsDone || PlayersResultViewModel is { HatOffeneBewertungen: true } or { HatGebucht: true };

        bool IJokerFenster.VorphaseLaeuft
        {
            get => VorphaseLaeuft;
            set => VorphaseLaeuft = value;
        }

        void IJokerFenster.LoeseVorphase() => LoeseVorphase();

        void IJokerFenster.WerteSonderregel() => WerteSonderregel();

        void IJokerFenster.TelefonlayoutGeaendert()
        {
            OnPropertyChanged(nameof(CurrentBuzzerLayout));
            OnPropertyChanged(nameof(MinispielSteuerungVisibility));
        }

        Task IJokerFenster.SpieleFrageAusAsync() => PrepareBuzzerlayoutAsync();

        Task<bool> IJokerFenster.HebeSperreInTeamregelAufAsync(IReadOnlyCollection<Guid> gesperrte) => HebeTeamregelSperreAufAsync(gesperrte);
    }
}
