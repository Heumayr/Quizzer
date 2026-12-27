using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Views.BuzzerViews;
using Quizzer.Views.GameViews.QuestionViews.Typed.Media;
using Quizzer.Views.StaticRessources;
using System.Windows.Input;
using System.Windows.Media;

namespace Quizzer.Views.GameViews
{
    public partial class CurrentQuestionViewModel : ViewModelBase
    {
        public GamePlayerViewModel? GamePlayerViewModel { get; set; }
        public GameMasterViewModel? GameMasterViewModel { get; set; }

        public PlayersResultViewModel? PlayersResultViewModel { get; set; }

        public BuzzerControlsViewModel? BuzzerControlsViewModel => StaticManager.BuzzerServerViewModel.BuzzerControlsViewModel;

        private string backgroundImagePath = Settings.BackgroundImagePath;
        public Brush HeaderBrush { get; set; } = Brushes.Black;

        public string BackgroundImagePath
        {
            get => backgroundImagePath;
            set
            {
                backgroundImagePath = value;
                OnPropertyChanged();
            }
        }

        protected override async Task OnloadAsync()
        {
            if (Coordinate == null)
                return;

            // Auf null MIT pruefen: QuestionBaseId ist Guid?, und "Guid? == Guid.Empty" ist bei
            // null FALSE - der Riegel wurde also gerade in dem Fall uebersprungen, fuer den es
            // ihn gibt. Leere Zellen legt der Rasteraufbau mit null an, nicht mit Guid.Empty;
            // der Spielleiter bekam dafuer ein Fehlerfenster mit "No question set to coordinate"
            // samt Stapelspur, statt der vorgesehenen Meldung.
            if (Coordinate.QuestionBaseId is null || Coordinate.QuestionBaseId == Guid.Empty)
            {
                UserPrompt.Inform("Keine Frage gesetzt.");
                return;
            }

            //reload question
            using var ctrlQ = new QuestionBasesController();
            Coordinate.QuestionBase = (await ctrlQ.GetAsync(Coordinate.QuestionBaseId));

            Coordinate.QuestionBase?.CalculateOrderdSteps();

            FinishStep = Coordinate.QuestionBase?.OrderedSteps.FirstOrDefault(s => s.IsFinish);

            PlayersResultViewModel = new PlayersResultViewModel
            {
                GamePlayerViewModel = GamePlayerViewModel,
                CurrentQuestionViewModel = this
            };

            await PlayersResultViewModel.SetCoordinateAsync(Coordinate);

            // M63: die Fragenart steht sofort am Beamer - das erste Enter gibt schon die Frage frei.
            await StartStepAsync(null);

            await OnModeldChanged();

            await Sperre.BeginneAsync();

            //Buzzer
            await PrepareBuzzerlayoutAsync();

            (Window as WindowBase)?.SetFullscreen(GameMasterViewModel?.Ansicht.IstVollbild ?? false);
        }

        private async Task OnModeldChanged()
        {
            OnPropertyChanged(nameof(QuestionOrderedSteps));
            Leiste.RaiseStepFlow();
            Vorlesen.Melde();

            OnPropertyChanged(nameof(CurrentStep));
            OnPropertyChanged(nameof(FinishStep));
            OnPropertyChanged(nameof(NextStep));
            OnPropertyChanged(nameof(CurrentStepContext));
            OnPropertyChanged(nameof(FinishStepContext));
            OnPropertyChanged(nameof(NextStepContext));

            OnPropertyChanged(nameof(IsDone));
            Kopf.MeldeAlles();
        }

        /// <summary>V5: der Countdown gehört dem Spiel, nicht dem Fenster - gestartet wird er hier.</summary>
        public Sub.CountdownViewModel? Countdown => GameMasterViewModel?.Countdown;

        private RelayCommand? startCountdownCommand;

        public ICommand StartCountdownCommand => startCountdownCommand ??= new RelayCommand(p =>
        {
            if (!int.TryParse(p?.ToString(), out var sekunden) || sekunden <= 0)
                return;

            // M33: ein neuer Countdown ist eine bewusste Handlung des Spielleiters - er gibt
            // eine vorige Zeitsperre frei. Läuft er ab, sperren die Telefone wieder.
            var buzzer = BuzzerControlsViewModel;
            _ = buzzer?.GibEingabenFreiAsync();
            Regeln.Beratungszeit.EigeneUhrLaeuft(); // P4-2
            Antwortzeit.VonHand();
            Countdown?.Starte(sekunden, () => _ = buzzer?.SperreWegenZeitAsync());
        });

        private RelayCommand? stopCountdownCommand;

        public ICommand StopCountdownCommand => stopCountdownCommand ??= new RelayCommand(_ => Countdown?.Stoppe());

        protected override async Task OnClosed()
        {
            // Ein Countdown überlebt die Frage nicht - sonst liefe er über dem Raster weiter.
            Countdown?.Stoppe();
            Aufdecken.Beende();

            await RaeumeBeamerAsync(); // P3-2: wartet auf die Speicherung des Abschlusses

            // Das Ergebnisfenster geht mit (sonst landeten spätere Bewertungen auf der vorigen Zelle) und bucht dabei.
            await SchliesseErgebnisfensterAsync();
            await Abschluss.ErledigeAsync();

            await Sperre.BeendeAsync();

            await ClearBuzzerLayouts();

            await base.OnClosed();
        }

        public GameGridCoordinate? Coordinate { get; set; }

        public bool IsDone
        {
            get
            {
                return Coordinate?.IsDone ?? false;
            }
            set
            {
                Coordinate?.SetDone(value, DateTimeOffset.Now);
                OnPropertyChanged();
                Kopf.MeldeAbschluss();
            }
        }

        public QuestionBase? Question => Coordinate?.QuestionBase;

        public BuzzerServerViewModel? BuzzerServerViewModel => StaticRessources.StaticManager.BuzzerServerViewModel;

        public override async Task VMSaveAsync()
        {
            if (Coordinate == null)
                return;

            using var ctrl = new GameGridCoordinatesController();

            await ctrl.UpdateAsync(Coordinate);
            await ctrl.SaveChangesAsync();
        }

        #region Buzzer

        private string buzzerState = string.Empty;

        public string BuzzerState
        {
            get => buzzerState;
            set
            {
                buzzerState = value;
                OnPropertyChanged();
            }
        }

        private AsyncRelayCommand? openResultsCommand;

        public ICommand OpenResultsCommand => openResultsCommand ??= new AsyncRelayCommand(OpenResultsAsync);

        private async Task OpenResultsAsync(object? commandParameter)
        {
            await OpenResultsAsync();
        }

        private async Task OnWinnerDeclared(Player? player, int round)
        {
            MediaPreviewCoordinator.StopRegisterdMedia(); //TODO other events bounded to on buzzer
            Antwortzeit.Beantwortet();
            Aufdecken.Gebuzzert();

            PlayersResultViewModel?.CurrentBuzzerWinner = player;

            await OpenResultsAsync();
        }

        /// <summary>
        /// Oeffnet das Ergebnisfenster und uebernimmt die Ergebniszeilen an die Zelle.
        /// <para>
        /// Passt die Zahl der Zeilen nicht zur Mannschaft, wird nichts uebernommen - aber auch
        /// nichts geworfen. Bis 2026-09-06 stand hier ein <c>throw</c>, und weil der Aufruf aus
        /// den Buzzer-Rueckrufen kommt, riss er mitten in der Runde die Anwendung mit.
        /// <c>PlayersResultViewModel.SetCoordinateAsync</c> gleicht die Zeilen inzwischen ab,
        /// sodass der Fall nur noch bei einem Fehler dort auftreten kann.
        /// </para>
        /// </summary>
        private async Task OpenResultsAsync()
        {
            ShowResultWindow();

            var newResults = PlayersResultViewModel?.Results;

            if (newResults == null || Coordinate == null || newResults.Count == 0)
                return;

            if (Coordinate.Game.Players.Count() != newResults.Count)
            {
                UserPrompt.Inform(
                    "Die Ergebniszeilen dieser Zelle passen nicht zur Mannschaft. Das Fenster "
                    + "zeigt trotzdem, was vorhanden ist – bitte die Punkte vor dem Abschließen prüfen.",
                    "Ergebnisse der Zelle");

                return;
            }

            Coordinate.QuestionResults = PlayersResultViewModel?.ZeilenDerZelle ?? newResults; // R4-4: samt behaltener Zeilen Abgewählter
        }

        /// <summary>
        /// Wer die Zelle richtig beantwortet hat - und noch mitspielt.
        /// <para>
        /// <b>Der Filter auf <c>Player != null</c> ist nicht kosmetisch.</b>
        /// <c>GamesController</c> setzt beim Laden <c>result.Player</c> aus der Mannschaft; wer
        /// aus dem Spiel genommen wurde, steht dort nicht mehr, und das <c>!</c> daneben
        /// unterdrueckt nur die Warnung. „Naechster waehlt aus" las danach
        /// <c>winners[0].Id</c> und fiel mit einer NullReferenceException - mitten im Abend, auf
        /// einer bereits gespielten Zelle. In der Spieldatenbank liegen heute drei solche
        /// Ergebniszeilen.
        /// </para>
        /// <para>
        /// Derselbe Filter steht in <c>GameGridCoordinateViewModel.WinnerEntries</c> schon
        /// laenger - hier fehlte er.
        /// </para>
        /// </summary>
        public List<Player> CoordinateCorrectedAnsweredPlayers =>
            Coordinate?.QuestionResults
                .Where(r => r.CorrectAnswered && r.Player != null)
                .Select(r => r.Player)
                .ToList() ?? new List<Player>();

        public bool SetNextChoosingPlayer { get; private set; } = false;

        private RelayCommand? exitSetNextChoosingPlayerCommand;
        public ICommand ExitSetNextChoosingPlayerCommand => exitSetNextChoosingPlayerCommand ??= new RelayCommand(ExitSetNextChoosingPlayer);

        private void ExitSetNextChoosingPlayer(object? commandParameter)
        {
            SetNextChoosingPlayer = true;
            Exit(null);
        }

        private RelayCommand? exitCommand;
        public ICommand ExitCommand => exitCommand ??= new RelayCommand(Exit);

        private void Exit(object? commandParameter)
        {
            Window?.Close();
        }

        #endregion Buzzer
    }
}
