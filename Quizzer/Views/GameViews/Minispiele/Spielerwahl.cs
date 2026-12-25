using LocalBuzzer.Service.Base.States.Minispiele;
using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Minispiele;
using Quizzer.Views.BuzzerViews;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.GameViews.Minispiele
{
    /// <summary>
    /// Spielerwahl im Fragefenster (M35 C2): beim Duell und bei Teilen oder Nehmen waehlt der Ausloeser am
    /// Telefon. Fehlt er, waehlt hier der Spielleiter; er kann das Paar auch jederzeit ueberschreiben (E1).
    /// </summary>
    public sealed class Spielerwahl : UcViewModelBase
    {
        private readonly MinispielSteuerung minispiel;

        internal Spielerwahl(MinispielSteuerung minispiel) => this.minispiel = minispiel;

        private BuzzerControlsViewModel? BuzzerControlsViewModel => minispiel.BuzzerControlsViewModel;

        private GameGridCoordinate? Coordinate => minispiel.Coordinate;

        private bool Teamspiel => Coordinate?.Game?.IsTeamGame == true;

        private const string SpielerwahlCaption = "Wer spielt";

        /// <summary>Die Mitspieler zur Auswahl - dieselbe Liste je Frage, sonst verloere die Auswahlliste ihre Wahl.</summary>
        public IReadOnlyList<Player> PaarSpieler { get; private set; } = [];

        /// <summary>Wer waehlt - vorbelegt mit dem Ausloeser.</summary>
        public Player? PaarWaehler { get; set; }

        /// <summary>Wen der Spielleiter dazu festlegt; leer heisst: der Ausloeser waehlt am Telefon.</summary>
        public Player? PaarPartner { get; set; }

        private MinigameProfile? SpielerwahlArt
            => minispiel.Minispiel is { } frage && MinigameProfiles.TryFor(frage.Kind, out var art) && art.ShowsPairChoice ? art : null;

        public Visibility MinispielPaarVisibility
            => minispiel.SteuerungVisibility == Visibility.Visible && SpielerwahlArt != null ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>„Gegner" bzw. „Partner (leer: wählt der Auslöser am Telefon)".</summary>
        public string PaarPartnerBeschriftung => $"{SpielerwahlArt?.PartnerLabel ?? "Partner"} (leer: wählt der Auslöser)";

        /// <summary>Die Beschriftung des Waehlenden - beim Gluecksrad dreht er (M35 C4).</summary>
        public string PaarWaehlerBeschriftung => $"{SpielerwahlArt?.ChooserLabel ?? "Wer fordert"} (Auslöser)";

        /// <summary>Ein Paar nur, wo es ein Gegenueber gibt - Erklaerbaer und Kartoffel waehlen einen (V12).</summary>
        public string PaarKnopfBeschriftung => SpielerwahlArt?.ChooserOnly == true ? "Spieler festlegen" : "Paar festlegen";

        private AsyncRelayCommand? setMinigamePairCommand;

        public ICommand SetMinigamePairCommand
            => setMinigamePairCommand ??= new AsyncRelayCommand(_ => SetzePaarAsync());

        /// <summary>Der Ausloeser, wenn er im Spiel mitspielt - sonst waehlt der Spielleiter.</summary>
        internal static Guid? AusloeserVon(Game? spielstand)
            => spielstand is { } spiel && spiel.Players.Any(p => p.Id == spiel.CurrentChoosingPlayerId)
                ? spiel.CurrentChoosingPlayerId
                : null;

        /// <summary>Stellt die Auswahl auf die neue Frage ein - aus <c>PrepareMinigame</c>.</summary>
        internal void BereiteVor()
        {
            PaarSpieler = Coordinate?.Game?.Players.Where(p => p != null).ToList() ?? [];
            PaarWaehler = PaarSpieler.FirstOrDefault(p => p.Id == AusloeserVon(Coordinate?.Game));
            PaarPartner = null;

            OnPropertyChanged(nameof(PaarSpieler));
            OnPropertyChanged(nameof(PaarWaehler));
            OnPropertyChanged(nameof(PaarPartner));
            OnPropertyChanged(nameof(MinispielPaarVisibility));
            Geaendert();
            minispiel.Erklaerbaer.Geaendert();
            minispiel.Hochstapler.Geaendert();
        }

        /// <summary>Ein Gegenueber waehlt der Spielleiter nur, wo die Art eines hat - beim Erklaerbaer nicht.</summary>
        public Visibility PaarPartnerVisibility => SpielerwahlArt?.ChooserOnly == true ? Visibility.Collapsed : Visibility.Visible;

        /// <summary>Beschriftungen der Paarwahl - aus <see cref="BereiteVor"/> und aus dem Ablauf.</summary>
        internal void Geaendert()
        {
            OnPropertyChanged(nameof(PaarPartnerBeschriftung));
            OnPropertyChanged(nameof(PaarWaehlerBeschriftung));
            OnPropertyChanged(nameof(PaarPartnerVisibility));
            OnPropertyChanged(nameof(PaarKnopfBeschriftung));
        }

        internal async Task SetzePaarAsync()
        {
            if (BuzzerControlsViewModel?.MinigameState == null || SpielerwahlArt == null)
                return;

            if (PaarWaehler == null || PaarWaehler.Id == PaarPartner?.Id)
            {
                UserPrompt.Inform("Bitte wählen, wer fordert – und als Gegenüber jemand anderen.", SpielerwahlCaption);
                return;
            }

            if (!await BuzzerControlsViewModel.SetMinigamePairAsync(PaarWaehler.Id, PaarPartner?.Id))
            {
                UserPrompt.Inform("Das Paar ließ sich nicht festlegen – beide müssen in diesem Spiel mitspielen"
                                  + (Teamspiel ? ", im Teamspiel in verschiedenen Teams." : "."), SpielerwahlCaption);
                return;
            }

            if (BuzzerControlsViewModel.MinigameState.Phase == MinigamePhase.Running)
                minispiel.ZeigeLaeuft();
        }

        /// <summary>Ohne jemanden, der waehlt, liefe die Runde ins Leere - dann sagt es das Fenster.</summary>
        internal bool PaarBereit()
        {
            if (SpielerwahlArt == null || BuzzerControlsViewModel?.MinigameState?.Rules is not IMinigamePairRules paar
                || paar.ChooserId != null)
                return true;

            UserPrompt.Inform("Wer das Feld aufgedeckt hat, ist nicht bekannt. Bitte unter „Minispiel“ wählen, wer "
                              + $"fordert, und „{PaarKnopfBeschriftung}“ drücken.", SpielerwahlCaption);
            return false;
        }
    }
}
