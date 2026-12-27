using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Sperre;
using Quizzer.Server;
using Quizzer.Views.GameViews.Fragefenster;
using Quizzer.Views.GameViews.Minispiele;
using Quizzer.Views.GameViews.Sonderregeln;
using Quizzer.Views.GameViews.Sperre;
using Quizzer.Views.GameViews.Spielerkarte;
using Quizzer.Views.GameViews.Sub;
using Quizzer.Views.GameViews.Teamregeln;
using Quizzer.Views.GameViews.Top10;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.GameViews
{
    /// <summary>
    /// Der Anschluss der Themen an das Fragefenster (AP11): jedes ist eine eigene Klasse mit eigenen Bindungen; hier steht nur,
    /// wie es am Fenster hängt und was es von ihm braucht.
    /// </summary>
    public partial class CurrentQuestionViewModel : IJokerFenster, IMinispielFenster, IRegelFenster, IAblaufFenster, IAntwortzeitFenster, ITop10Fenster, IAufdeckFenster, ISperrFenster, IBeisitzerFenster, IAbschlussFenster
    {
        private JokerSteuerung? joker;
        private PublikumSteuerung? publikum;
        private MinispielSteuerung? minispielsteuerung;
        private SonderregelSteuerung? regeln;
        private Schaetzauswertung? schaetzung;
        private Ablaufleiste? leiste;
        private Vorlesetext? vorlesen;
        private Fragenkopf? kopf;
        private Buzzerhinweis? buzzerhinweis;
        private AntwortzeitSteuerung? antwortzeit;
        private Antwortaufdeckung? aufdeckung;
        private Top10Steuerung? top10;
        private Aufdecksteuerung? aufdecken;
        private Antwortsperre? sperre;

        /// <summary>Die Joker an dieser Frage: Runde davor, Wirkung, Sperre aufheben.</summary>
        public JokerSteuerung Joker => joker ??= new JokerSteuerung(this);

        /// <summary>Die Abstimmung der Zuschauer an dieser Frage (E07).</summary>
        internal PublikumSteuerung Publikum => publikum ??= new PublikumSteuerung(() => BuzzerControlsViewModel);

        /// <summary>Das Minispiel dieser Frage: starten, wiederholen, abbrechen, werten.</summary>
        public MinispielSteuerung Minispielsteuerung => minispielsteuerung ??= new MinispielSteuerung(this);

        /// <summary>Sonder- und Teamregel der Zelle: Vorphase, Wertung, Auflösung.</summary>
        public SonderregelSteuerung Regeln => regeln ??= new SonderregelSteuerung(this);

        /// <summary>Die Auswertung einer Schätzfrage.</summary>
        public Schaetzauswertung Schaetzung => schaetzung ??= new Schaetzauswertung(() => Question, () => PlayersResultViewModel);

        /// <summary>Wo die Frage steht und was der nächste Schritt zeigt.</summary>
        public Ablaufleiste Leiste => leiste ??= new Ablaufleiste(this);

        /// <summary>Was jetzt vorzulesen ist und was die Mitspieler dabei sehen.</summary>
        public Vorlesetext Vorlesen => vorlesen ??= new Vorlesetext(this);

        /// <summary>Titel, Kategorie, Notiz und Punkte der Frage.</summary>
        public Fragenkopf Kopf => kopf ??= new Fragenkopf(() => Coordinate, () => PointsNowRight, () => Regeln.AntwortetAllein);

        /// <summary>Der Satz, wenn die Frage die Telefone braucht und der Buzzer-Server nicht läuft.</summary>
        public Buzzerhinweis Buzzerhinweis => buzzerhinweis ??= new Buzzerhinweis(() => Coordinate);

        /// <summary>Der Countdown, der von selbst startet (M52).</summary>
        internal AntwortzeitSteuerung Antwortzeit => antwortzeit ??= new AntwortzeitSteuerung(this);

        /// <summary>Welche Antworten der Beamer schon gezeigt hat - mehr bekommen die Telefone nicht (M62).</summary>
        internal Antwortaufdeckung Aufdeckung => aufdeckung ??= new Antwortaufdeckung(() => Question);

        /// <summary>„Top 10" (M54): wer nennt, was aufgedeckt ist, wer gewinnt.</summary>
        public Top10Steuerung Top10 => top10 ??= new Top10Steuerung(this);

        /// <summary>Die Aufdeckfrage (M78): Stärke von Hand, einzelne Flächen, Automatik.</summary>
        public Aufdecksteuerung Aufdecken => aufdecken ??= new Aufdecksteuerung(this);

        /// <summary>„Sperre statt Minuspunkte": wer nach einer falschen Antwort aussetzt, und die Freigabe von Hand.</summary>
        public Antwortsperre Sperre => sperre ??= new Antwortsperre(this);

        /// <summary>Die KI neben der Frage (M81): Antworten beurteilen, ein Hinweis mehr, Wissenswertes. Nur für den Spielleiter.</summary>
        internal KiBeisitzerViewModel Beisitzer => field ??= new KiBeisitzerViewModel(this);

        /// <summary>Die Rückfrage beim Schließen, wenn gewertet, aber nicht abgeschlossen ist (M82).</summary>
        internal Abschlussfrage Abschluss => field ??= new Abschlussfrage(this);

        private Nebenfenster Beisitzerfenster => field ??= new Nebenfenster(() => new KiBeisitzerView { DataContext = Beisitzer });

        public Visibility BeisitzerVisibility => KiZugang.Moeglich && Question is { } frage && KiFragenleser.Kennt(frage.Typ) ? Visibility.Visible : Visibility.Collapsed;

        public ICommand BeisitzerCommand => field ??= new RelayCommand(_ => Beisitzerfenster.Zeige(Window));

        // --- Was Beamer, Karten und die übrigen Teile lesen ---

        /// <summary>Die Tafel des Minispiels - für Beamer und Spielleiter dasselbe Objekt.</summary>
        public ReaktionAnzeige Reaktion => Minispielsteuerung.Reaktion;

        /// <summary>Titel, Regeltext und Stand der Regel - für Beamer und Spielleiter dasselbe Objekt.</summary>
        public SonderregelAnzeige Sonderregel => Regeln.Anzeige;

        /// <summary>Eine Vorphase liegt auf den Telefonen - die Frage kommt danach.</summary>
        internal bool VorphaseLaeuft => Regeln.VorphaseLaeuft;

        /// <summary>Was „richtig" in diesem Moment bringt - dieselbe Rechnung wie die Karten (<see cref="Hinweispunkte.PunkteJetzt"/>).</summary>
        public int PointsNowRight => Hinweispunkte.PunkteJetzt(Coordinate, this);

        private IEnumerable<PlayerResultContext> Karten => (PlayersResultViewModel?.PlayerResultContextList ?? []).Where(k => k.Player != null);

        private void TelefonlayoutGeaendert()
        {
            OnPropertyChanged(nameof(CurrentBuzzerLayout));
            Minispielsteuerung.MeldeTelefonlayout();
        }

        // --- IAbschlussFenster ---

        bool IAbschlussFenster.IstGewertet => ((IJokerFenster)this).IstGewertet;

        bool IAbschlussFenster.BewertungOffen => PlayersResultViewModel is { HatOffeneBewertungen: true };

        bool IAbschlussFenster.SchliesstGeradeAb
            => PlayersResultViewModel is { IsDoneAndShowFinishState: true } or { LaufendesAbschliessen.IsCompleted: false };

        // --- IJokerFenster ---

        PublikumSteuerung IJokerFenster.Publikum => Publikum;

        IEnumerable<PlayerResultContext> IJokerFenster.Karten => Karten;

        bool IJokerFenster.IstTeamregel => Regeln.Team.Regel?.Profil.IstTeamregel == true;

        bool IJokerFenster.IstGewertet => IsDone || PlayersResultViewModel is { HatOffeneBewertungen: true } or { HatGebucht: true };

        bool IJokerFenster.VorphaseLaeuft
        {
            get => Regeln.VorphaseLaeuft;
            set => Regeln.VorphaseLaeuft = value;
        }

        void IJokerFenster.LoeseVorphase() => Regeln.LoeseVorphase();

        void IJokerFenster.WerteSonderregel() => Regeln.WerteSonderregel();

        void IJokerFenster.TelefonlayoutGeaendert() => TelefonlayoutGeaendert();

        Task IJokerFenster.SpieleFrageAusAsync() => PrepareBuzzerlayoutAsync();

        Task<bool> IJokerFenster.HebeSperreInTeamregelAufAsync(IReadOnlyCollection<Guid> gesperrte) => Regeln.Team.HebeSperreAufAsync(gesperrte);

        // --- IMinispielFenster ---

        bool IMinispielFenster.VorphaseLaeuft => VorphaseLaeuft;

        Task IMinispielFenster.OpenResultsAsync() => OpenResultsAsync();

        // --- IRegelFenster ---

        IEnumerable<PlayerResultContext> IRegelFenster.Karten => Karten;

        bool IRegelFenster.FrageLesbar => CurrentStep is { IsStart: false } && Aufdeckung.Vollstaendig;

        void IRegelFenster.TelefonlayoutGeaendert() => TelefonlayoutGeaendert();

        void IRegelFenster.PunkteGeaendert()
        {
            Kopf.MeldePunkte();
            PlayersResultViewModel?.MeldeGewinnerwerte();
        }

        Task IRegelFenster.SpieleFrageAusAsync() => PrepareBuzzerlayoutAsync();

        // --- ITop10Fenster ---

        IEnumerable<PlayerResultContext> ITop10Fenster.Karten => Karten;

        bool ITop10Fenster.IstGebucht => IsDone || PlayersResultViewModel is { HatGebucht: true };

        Task ITop10Fenster.OpenResultsAsync() => OpenResultsAsync();

        // --- IAufdeckFenster ---

        bool IAufdeckFenster.VorphaseLaeuft => VorphaseLaeuft;

        void IAufdeckFenster.Weiter() => SetStepsView(CurrentStep);

        // --- ISperrFenster ---

        BuzzerControlsLayout ISperrFenster.AntwortLayout => Regeln.Team.AntwortLayout;

        bool ISperrFenster.IstGespielt => IsDone || PlayersResultViewModel is { HatGebucht: true };

        Aussetzer? ISperrFenster.Aussetzer => GameMasterViewModel?.Aussetzer;

        // --- IBeisitzerFenster ---

        IEnumerable<PlayerResultContext> IBeisitzerFenster.Karten => Karten;

        bool IBeisitzerFenster.IstGebucht => IsDone || PlayersResultViewModel is { HatGebucht: true };

        // --- IAntwortzeitFenster ---

        Game? IAntwortzeitFenster.Spiel => Coordinate?.Game;

        bool IAntwortzeitFenster.FrageOffen => !IsDone && !VorphaseLaeuft && Regeln.Regel is not TeamberatungAblauf;

        bool IAntwortzeitFenster.AntwortenVollstaendig => Aufdeckung.Vollstaendig;

        void IAntwortzeitFenster.GibEingabenFrei() => _ = BuzzerControlsViewModel?.GibEingabenFreiAsync();

        void IAntwortzeitFenster.SperreWegenZeit() => _ = BuzzerControlsViewModel?.SperreWegenZeitAsync();
    }
}
