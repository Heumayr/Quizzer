using LocalBuzzer.Service.Base;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.Views.StaticRessources;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using static LocalBuzzer.Service.Base.States.BuzzerKeySelector;

namespace Quizzer.Views.BuzzerViews
{
    public partial class BuzzerControlsViewModel : UcViewModelBase, IDisposable
    {
        public Func<Player?, int, Task>? WinnerDeclared { get; set; }

        public Func<SelectionResult, Task>? PlayerSelectedKeys;

        public Func<ConcurrentDictionary<Guid, SelectionResult>, Task>? AllPlayersSelectedKeys;

        private BuzzerServerViewModel? BuzzerServerViewModel { get; set; }

        public BuzzerController? BuzzerController => BuzzerServerViewModel?._server?.BuzzerController;

        public Game? Game => BuzzerServerViewModel?.Game;

        public Brush BackgroundBrush => BuzzerServerViewModel?.BackgroundBrush ?? Brushes.DarkGray;

        public void SetBuzzerVerverViewModel(BuzzerServerViewModel viewModel)
        {
            StaticManager.BuzzerServerViewModel.PlayerConnectionStateChanged -= OnPlayerConnectionStateChanged;
            StaticManager.BuzzerServerViewModel.PlayerConnectionStateChanged += OnPlayerConnectionStateChanged;

            var ctrl = viewModel._server?.BuzzerController;

            //guard
            ctrl?.EventBus.RoundReset -= OnReset;
            ctrl?.EventBus.WinnerDeclared -= OnBuzzerWinner;
            ctrl?.EventBus.BuzzedLate -= OnBuzzedLate;
            ctrl?.EventBus.ClientAssigned -= OnAssigned;

            ctrl?.EventBus.PlayerSelectedKeys -= OnPlayerSelectedKeys;
            ctrl?.EventBus.AllPlayersSelectedKeys -= OnAllPlayerSelectedKeys;

            //add
            ctrl?.EventBus.RoundReset += OnReset;
            ctrl?.EventBus.WinnerDeclared += OnBuzzerWinner;
            ctrl?.EventBus.BuzzedLate += OnBuzzedLate;
            ctrl?.EventBus.ClientAssigned += OnAssigned;

            ctrl?.EventBus.PlayerSelectedKeys += OnPlayerSelectedKeys;
            ctrl?.EventBus.AllPlayersSelectedKeys += OnAllPlayerSelectedKeys;

            SubscribeInputEvents(ctrl);
            SubscribeMinigameEvents(ctrl);

            BuzzerServerViewModel = viewModel;
        }

        private void OnPlayerConnectionStateChanged(object? sender, ServerState e)
        {
            OnPropertyChanged(nameof(BackgroundBrush));
            RefreshConnections();
        }

        private AsyncRelayCommand? closeRoundCommand;

        public ICommand CloseRoundCommand => closeRoundCommand ??= new AsyncRelayCommand(
            CloseRoundAsync, _ => BuzzerServerViewModel?.IsBuzzerServerRunning ?? false);

        /// <summary>
        /// Schließt die Runde, ohne auf die fehlenden Abgaben zu warten.
        /// <para>
        /// <b>Der Notausgang für den Abend.</b> Eine Schätzfragen- oder Multiple-Choice-Runde
        /// schließt sonst nur, wenn <b>restlos jeder</b> Mitspieler abgegeben hat. Ein leerer
        /// Akku, ein iPhone mit gesperrtem Bildschirm oder jemand ganz ohne Telefon genügt, und
        /// die Frage bekommt nie ihre Auswertung.
        /// </para>
        /// <para>
        /// <b>Nicht dasselbe wie „Runde zurücksetzen".</b> Das wirft die Tipps weg; das hier
        /// wertet mit dem aus, was da ist.
        /// </para>
        /// </summary>
        public async Task CloseRoundAsync(object? commandParameter)
        {
            try
            {
                if (BuzzerController is null)
                    return;

                await BuzzerController.LockAllAsync();
            }
            catch (Exception ex)
            {
                ExceptionManager.HandleException(ex);
            }
        }

        private bool eingabenGesperrt;

        /// <summary>M33: nach Ablauf des Countdowns gesperrt, bis der Spielleiter freigibt.</summary>
        public bool EingabenGesperrt
        {
            get => eingabenGesperrt;
            private set
            {
                eingabenGesperrt = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(FreigabeVisibility));
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public Visibility FreigabeVisibility => EingabenGesperrt ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>
        /// Der Countdown ist abgelaufen (M33, 2026-10-23): die Telefone nehmen nichts mehr an, bis
        /// <see cref="GibEingabenFreiAsync"/>. Ohne laufenden Server geschieht nichts.
        /// </summary>
        public async Task SperreWegenZeitAsync()
        {
            try
            {
                if (BuzzerController is null)
                    return;

                await BuzzerController.SperreWegenZeitAsync();
                EingabenGesperrt = true;
            }
            catch (Exception ex)
            {
                ExceptionManager.HandleException(ex);
            }
        }

        public async Task GibEingabenFreiAsync()
        {
            try
            {
                if (BuzzerController is null || !EingabenGesperrt)
                    return;

                await BuzzerController.GibEingabenFreiAsync();
                EingabenGesperrt = false;
            }
            catch (Exception ex)
            {
                ExceptionManager.HandleException(ex);
            }
        }

        private AsyncRelayCommand? freigebenCommand;

        public ICommand FreigebenCommand => freigebenCommand ??= new AsyncRelayCommand(_ => GibEingabenFreiAsync(), _ => EingabenGesperrt);

        private AsyncRelayCommand? resetRoundCommand;

        public ICommand ResetRoundCommand => resetRoundCommand ??= new AsyncRelayCommand(ResetRoundAsync, _ => BuzzerServerViewModel?.IsBuzzerServerRunning ?? false);

        /// <summary>
        /// Spielt eine Runde auf die Telefone aus.
        /// <para>
        /// Ohne laufenden Server geschieht nichts. Das ist ein Normalzustand, kein Fehler: bis
        /// 2026-09-05 warf diese Stelle, und nach einem "Server beenden" brachte jede geoeffnete
        /// und jede geschlossene Frage ein Fehlerfenster mit sich.
        /// </para>
        /// </summary>
        public async Task ResetRoundAsync(object? commandParameter)
        {
            try
            {
                if (BuzzerServerViewModel is null || BuzzerController is null || Game is null)
                    return;

                var buzzerLayout = BuzzerControlsLayout.None;

                if (commandParameter is BuzzerControlsLayout bcl)
                    buzzerLayout = bcl;

                await BuzzerController.ResetRoundAsync(Game.CurrentRound, buzzerLayout);

                // Eine neue Runde hebt die Zeitsperre am Server auf (ResetLayouts) - hier ebenso.
                EingabenGesperrt = false;
            }
            catch (Exception ex)
            {
                ExceptionManager.HandleException(ex);
            }
        }

        /// <summary>
        /// Ein Telefon hat sich angemeldet. Die Spielerliste haengt am Verbindungszustand und
        /// zieht ueber <see cref="RefreshConnections"/> nach; hier ist nur der Sprung auf den
        /// Oberflaechen-Thread noetig.
        /// <para>
        /// Bis 2026-09-05 stand hier ein leerer <c>RunOnUi</c>-Rumpf. Der blockierte den
        /// Hub-Thread mitten im Handshake, solange die Oberflaeche beschaeftigt war - fuer nichts.
        /// </para>
        /// </summary>
        public void OnAssigned(string displayName, Guid guid)
        {
            _ = RunOnUiAsync(RefreshConnections);
        }

        public async void OnPlayerSelectedKeys(SelectionResult selectionResult, int runde)
        {
            try
            {
                // P12-1: wie beim Tipp - eine Wahl aus der Runde vor „Runde zurücksetzen“ zeigt die neue nirgends.
                await RunOnUiAsync(async () =>
                {
                    if (SeitherZurueckgesetzt(runde))
                        return;

                    TrackSelection(selectionResult.PlayerId, selectionResult.SelectedKeys);

                    if (PlayerSelectedKeys != null)
                        await PlayerSelectedKeys.Invoke(selectionResult);
                });
            }
            catch (Exception ex)
            {
                ExceptionManager.HandleException(ex);
            }
        }

        public async void OnAllPlayerSelectedKeys(ConcurrentDictionary<Guid, SelectionResult> selectionResultsDic, int runde)
        {
            try
            {
                await RunOnUiAsync(async () =>
                {
                    if (AllPlayersSelectedKeys != null && !SeitherZurueckgesetzt(runde))
                        await AllPlayersSelectedKeys.Invoke(selectionResultsDic);
                });
            }
            catch (Exception ex)
            {
                ExceptionManager.HandleException(ex);
            }
        }

        public async void OnBuzzerWinner(Player? player, int round)
        {
            try
            {
                TrackWinner(player?.Id);

                await RunOnUiAsync(async () =>
                {
                    // M37 T4: mit dem Gewinner ist sein Team gesperrt - der Knopf „Team wieder freigeben“ erscheint.
                    TeamSperreGeaendert();

                    if (WinnerDeclared != null)
                        await WinnerDeclared.Invoke(player, round);
                });

                //await Application.Current.Dispatcher.InvokeAsync(async () =>
                //{
                //    if (WinnerDeclared != null)
                //        await WinnerDeclared.Invoke(player, round);
                //});
            }
            catch (Exception ex)
            {
                ExceptionManager.HandleException(ex);
            }
        }

        /// <summary>Wer knapp dahinter war (M82) - nur für den Spielleiter, falls der Gewinner danebenliegt.</summary>
        public void OnBuzzedLate(Player player, TimeSpan behind, int resetCount) => RunOnUi(() =>
        {
            if (!SeitherZurueckgesetzt(resetCount))
                Find(player.Id)?.SetBehind(behind);
        });

        /// <summary>
        /// Stellt die Tastenwahl auf die Frage ein. <paramref name="showDesignations"/> wurde bis
        /// 2026-09-05 durch ein festes <c>true</c> ersetzt - der Schalter des Editors blieb wirkungslos.
        /// <paramref name="revealed"/>: die schon aufgedeckten Tasten, <c>null</c> für alle (M62).
        /// </summary>
        public async Task SetKeySelectorDictionary(Dictionary<string, string>? keySelectorDic, int maxAllowedSelections = 1, bool showDesignations = true, Guid? questionId = null, bool ordered = false, List<string>? prompts = null, bool trueFalse = false, IReadOnlyCollection<string>? revealed = null)
        {
            var info = new BuzzerKeySelectorInfo()
            {
                MaxAllowedSelections = maxAllowedSelections,
                KeysAndDesignations = keySelectorDic ?? new(),
                ShowDesignations = showDesignations,
                QuestionId = questionId,
                Ordered = ordered,
                Prompts = prompts ?? new(),
                TrueFalse = trueFalse
            };

            BuzzerController?.StateManager.BuzzerKeySelector.SetKeys(info, revealed);
        }

        /// <summary>Der Beamer hat Antworten aufgedeckt (M62). Ohne laufenden Server geschieht nichts.</summary>
        public async Task RevealKeysAsync(Guid questionId, IReadOnlyCollection<string> keys)
        {
            try
            {
                if (BuzzerController is { } steuerung)
                    await steuerung.RevealKeysAsync(questionId, keys);
            }
            catch (Exception ex)
            {
                ExceptionManager.HandleException(ex);
            }
        }

        /// <summary>
        /// Eine neue Runde wurde ausgespielt: die Abgaben der letzten gelten nicht mehr, und die
        /// Rundennummer in der Kopfzeile stimmt nicht mehr.
        /// </summary>
        public void OnReset(int round)
        {
            ClearRound();
            MinigameReset?.Invoke();
            AnswerRoundReset?.Invoke();
        }

        public void Dispose()
        {
            var ctrl = BuzzerServerViewModel?._server?.BuzzerController;
            ctrl?.EventBus.RoundReset -= OnReset;
            ctrl?.EventBus.WinnerDeclared -= OnBuzzerWinner;
            ctrl?.EventBus.BuzzedLate -= OnBuzzedLate;
            ctrl?.EventBus.ClientAssigned -= OnAssigned;

            ctrl?.EventBus.PlayerSelectedKeys -= OnPlayerSelectedKeys;
            ctrl?.EventBus.AllPlayersSelectedKeys -= OnAllPlayerSelectedKeys;

            UnsubscribeInputEvents(ctrl);
            UnsubscribeMinigameEvents(ctrl);

            // Das Abo haengt am prozessweiten BuzzerServerViewModel und ueberlebt sonst jedes
            // Entsorgen: nach mehrmaligem Start liefen tote ViewModels bei jedem Verbindungs-
            // wechsel ihre Spielerlisten durch.
            StaticManager.BuzzerServerViewModel.PlayerConnectionStateChanged -= OnPlayerConnectionStateChanged;

            BuzzerServerViewModel = null;
        }
    }
}