using LocalBuzzer.Service;
using LocalBuzzer.Service.Base.States;
using Microsoft.AspNetCore.Http;
using Newtonsoft.Json.Linq;
using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.Extentions;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Views.BuzzerViews;
using Quizzer.Views.GameViews.QuestionViews;
using Quizzer.Views.GameViews.QuestionViews.Typed.Media;
using Quizzer.Views.StaticRessources;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows;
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


        public CurrentQuestionViewModel()
        {
            //StaticManager.BuzzerServerViewModel.PlayerConnectionStateChanged += OnPlayerConnectionStateChanged;
        }

        protected override async Task OnloadAsync()
        {
            //OnPlayerConnectionStateChanged(this, StaticManager.BuzzerServerViewModel.ServerState);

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

            NextStep = Coordinate.QuestionBase?.OrderedSteps.FirstOrDefault();
            FinishStep = Coordinate.QuestionBase?.OrderedSteps.FirstOrDefault(s => s.IsFinish);

            PlayersResultViewModel = new PlayersResultViewModel
            {
                GamePlayerViewModel = GamePlayerViewModel,
                CurrentQuestionViewModel = this
            };
            //_resultWindow = new PlayersResultView();
            //_resultWindow.DataContext = PlayersResultViewModel;

            await PlayersResultViewModel.SetCoordinateAsync(Coordinate);

            await OnModeldChanged();

            //Buzzer
            await PrepareBuzzerlayoutAsync();

            (Window as WindowBase)?.SetFullscreen(GameMasterViewModel?.IsFullScreen ?? false);
        }

        protected override Task OnWindow_ContentRenderedAsync()
        {
            return base.OnWindow_ContentRenderedAsync();
        }

        private async Task OnModeldChanged()
        {
            OnPropertyChanged(nameof(QuestionType));
            OnPropertyChanged(nameof(QuestionDesignation));
            OnPropertyChanged(nameof(QuestionDesignationShort));
            OnPropertyChanged(nameof(QuestionCategory));
            OnPropertyChanged(nameof(QuestionNotes));
            OnPropertyChanged(nameof(QuestionDifficulty));
            OnPropertyChanged(nameof(Phase));
            OnPropertyChanged(nameof(CurrentPoints));
            OnPropertyChanged(nameof(CurrentMinusPoints));

            OnPropertyChanged(nameof(QuestionOrderedSteps));

            OnPropertyChanged(nameof(CurrentStep));
            OnPropertyChanged(nameof(FinishStep));
            OnPropertyChanged(nameof(NextStep));
            OnPropertyChanged(nameof(CurrentStepContext));
            OnPropertyChanged(nameof(FinishStepContext));
            OnPropertyChanged(nameof(NextStepContext));

            OnPropertyChanged(nameof(IsDone));
            OnPropertyChanged(nameof(DoneStateText));
            OnPropertyChanged(nameof(WindowTitle));
            OnPropertyChanged(nameof(QuestionSummary));
            OnPropertyChanged(nameof(QuestionNotesLine));
            OnPropertyChanged(nameof(NotesVisibility));
            RaisePointsNow();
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
            beratungszeitLaeuft = false; // P4-2: ab jetzt läuft die Uhr der Spielleitung - die Sprecher beenden sie nicht
            Countdown?.Starte(sekunden, () => _ = buzzer?.SperreWegenZeitAsync());
        });

        private RelayCommand? stopCountdownCommand;

        public ICommand StopCountdownCommand => stopCountdownCommand ??= new RelayCommand(_ => Countdown?.Stoppe());

        protected override async Task OnClosed()
        {
            // Ein Countdown überlebt die Frage nicht - sonst liefe er über dem Raster weiter.
            Countdown?.Stoppe();

            await RaeumeBeamerAsync(); // P3-2: wartet auf die Speicherung des Abschlusses

            // Das Ergebnisfenster geht mit (sonst landeten spätere Bewertungen auf der vorigen Zelle) und bucht dabei.
            await SchliesseErgebnisfensterAsync();

            await ClearBuzzerLayouts();

            await base.OnClosed();
        }

        //private Brush backgroundBrush = Brushes.DarkGray;

        //public Brush BackgroundBrush
        //{
        //    get => backgroundBrush;
        //    set
        //    {
        //        backgroundBrush = value;
        //        OnPropertyChanged();
        //    }
        //}

        //private void OnPlayerConnectionStateChanged(object? sender, ServerState e)
        //{
        //    BackgroundBrush = e switch
        //    {
        //        ServerState.None => Brushes.DarkGray,
        //        ServerState.Running => Brushes.Red,
        //        ServerState.Stopping => Brushes.Red,
        //        ServerState.Stopped => Brushes.DarkGray,
        //        ServerState.AllConnected => Brushes.Black,
        //        ServerState.ActiveState => Brushes.Black,
        //        _ => Brushes.Red
        //    };

        //    BuzzerState = e.DescriptionOrString();
        //}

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
                OnPropertyChanged(nameof(IsDoneBrush));
                OnPropertyChanged(nameof(DoneStateText));
            }
        }

        public Brush IsDoneBrush
        {
            get
            {
                if (IsDone)
                {
                    return Brushes.DarkRed;
                }

                return Brushes.Black;
            }
        }

        public QuestionBase? Question => Coordinate?.QuestionBase;

        /// <summary>Titel des Fragefensters, mit der Kurzbezeichnung der Frage.</summary>
        public string WindowTitle
        {
            get
            {
                var kurz = Question?.DesignationShort;

                if (string.IsNullOrWhiteSpace(kurz))
                    kurz = Question?.Designation;

                return string.IsNullOrWhiteSpace(kurz) ? "Frage" : $"Frage – {kurz}";
            }
        }

        /// <summary>
        /// Kategorie, Stufe, Punkte und Phase in einer Zeile. Sie stand bisher in neun einzelnen
        /// schreibgeschuetzten Textfeldern, die ein Viertel des Fensters belegten.
        /// </summary>
        public string QuestionSummary
        {
            get
            {
                if (Question == null)
                    return string.Empty;

                var teile = new List<string>();

                if (!string.IsNullOrWhiteSpace(QuestionCategory))
                    teile.Add(QuestionCategory);

                teile.Add(QuestionType);
                teile.Add($"Stufe {(int)Question.Difficulty}");
                teile.Add($"{CurrentPoints} / −{CurrentMinusPoints} Punkte");
                teile.Add($"Phase {Phase}");

                return string.Join(" · ", teile);
            }
        }

        /// <summary>Die Notizen des Spielleiters; die Spieler sehen sie nicht.</summary>
        public string QuestionNotesLine =>
            string.IsNullOrWhiteSpace(QuestionNotes) ? string.Empty : $"Notiz: {QuestionNotes}";

        public Visibility NotesVisibility =>
            string.IsNullOrWhiteSpace(QuestionNotes) ? Visibility.Collapsed : Visibility.Visible;

        /// <summary>
        /// Ob die Zelle abgeschlossen ist, als Satz. Bisher trug das allein ein duenner
        /// dunkelroter Rahmen, den man leicht uebersieht.
        /// </summary>
        public string DoneStateText =>
            IsDone ? "Zelle abgeschlossen" : "Noch nicht abgeschlossen";

        public BuzzerServerViewModel? BuzzerServerViewModel => StaticRessources.StaticManager.BuzzerServerViewModel;

        public override async Task VMSaveAsync()
        {
            if (Coordinate == null)
                return;

            using var ctrl = new GameGridCoordinatesController();

            await ctrl.UpdateAsync(Coordinate);
            await ctrl.SaveChangesAsync();
        }

        public string QuestionType => Question?.TypDisplayName ?? String.Empty;
        public string QuestionDesignation => Question?.Designation ?? String.Empty;
        public string QuestionDesignationShort => Question?.DesignationShort ?? String.Empty;
        public string QuestionCategory => Question?.Category?.Designation ?? String.Empty;
        public string QuestionNotes => Question?.Notes ?? String.Empty;
        public string QuestionDifficulty => Question?.Difficulty.DescriptionOrString().ToString() ?? String.Empty;
        public int Phase => Coordinate?.Phase ?? 0;
        public int CurrentPoints => Coordinate?.CurrentPoints ?? 0;
        public int CurrentMinusPoints => Coordinate?.CurrentMinusPoints ?? 0;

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