using LocalBuzzer.Service.Base;
using LocalBuzzer.Service.Base.States.Minispiele;
using Quizzer.DataModels.Questions.Minispiele;
using Quizzer.Views.StaticRessources;

namespace Quizzer.Views.BuzzerViews
{
    /// <summary>
    /// Minispiel-Teil der Buzzer-Steuerung (M35 B3): stellt den Rahmen am Server ein, reicht die
    /// Befehle des Spielleiters durch und die Abgaben auf den Oberflaechen-Thread zurueck.
    /// </summary>
    public partial class BuzzerControlsViewModel
    {
        /// <summary>Ein Spieler hat im Minispiel abgegeben.</summary>
        public Func<MinigameSubmission, Task>? MinigameSubmitted;

        /// <summary>Eine Runde ist zu oder das Minispiel abgebrochen.</summary>
        public Func<MinigameRoundClosed, Task>? MinigameRoundClosed;

        /// <summary>Der Countdown ist um - erst jetzt steht der Inhalt der Runde im Zustand (M48).</summary>
        public Action? MinigameBegun;

        /// <summary>"Runde zuruecksetzen" hat das Minispiel am Server auf Anfang gestellt.</summary>
        public Action? MinigameReset;

        /// <summary>Der Rahmen am Server, solange er laeuft.</summary>
        public MinigameState? MinigameState => BuzzerController?.StateManager.MinigameState;

        public void SetMinigameInfo(MinigameSetup? setup)
        {
            if (setup != null)
                MinigameState?.Configure(setup);
        }

        public Task<bool> StartMinigameRoundAsync()
            => BuzzerController?.StartMinigameRoundAsync() ?? Task.FromResult(false);

        public Task<bool> RepeatMinigameRoundAsync()
            => BuzzerController?.RepeatMinigameRoundAsync() ?? Task.FromResult(false);

        public Task AbortMinigameAsync()
            => BuzzerController?.AbortMinigameAsync() ?? Task.CompletedTask;

        /// <summary>Schliesst die laufende Runde - beim Erklaerbaer nach „Verraten" (M35 C6).</summary>
        public Task CloseMinigameRoundAsync()
            => BuzzerController?.CloseMinigameRoundAsync() ?? Task.CompletedTask;

        /// <summary>Nur diese duerfen die gewoehnliche Frage beantworten (M35 C3b); <c>null</c>: alle. Mit Satz je Gesperrtem (C7b).</summary>
        public Task SetAnswerersAsync(IReadOnlyCollection<Guid>? antwortende, IReadOnlyDictionary<Guid, string>? saetze = null)
        {
            MerkeAntwortende(antwortende);

            return BuzzerController?.SetAnswerersAsync(antwortende, saetze) ?? Task.CompletedTask;
        }

        /// <summary>Die Joker-Runde ist eingeloest - die Telefone erfahren, was gilt und was abgelehnt ist (V12).</summary>
        public Task<bool> ConfirmJokersAsync(IReadOnlyCollection<Guid> eingeloest)
            => BuzzerController?.ConfirmJokersAsync(eingeloest) ?? Task.FromResult(false);

        /// <summary>Hebt die Sperre auf, ohne zu senden - das tut das Zuruecksetzen danach.</summary>
        public void ClearAnswerers()
        {
            MerkeAntwortende(null);
            BuzzerController?.StateManager.AnswerLock.Clear();
        }

        /// <summary>Der Spielleiter lost für jedes Team ohne Stellvertreter (M37 T10, E1).</summary>
        public Task<bool> DrawOpenProxiesAsync()
            => BuzzerController?.DrawOpenProxiesAsync() ?? Task.FromResult(false);

        /// <summary>Die Spielleitung lässt in der Staffel die zuletzt abgelehnte Antwort gelten (M37 T11, E1).</summary>
        public Task<bool> AcceptLastRelayAnswerAsync()
            => BuzzerController?.AcceptLastRelayAnswerAsync() ?? Task.FromResult(false);

        /// <summary>Die Spielleitung gibt in der Staffel für das Team am Zug weiter (M37 T11, E1).</summary>
        public Task<bool> PassRelayAsync()
            => BuzzerController?.PassRelayAsync() ?? Task.FromResult(false);

        /// <summary>Der Spielleiter legt fest, wer spielt (M35 C2, E1).</summary>
        public Task<bool> SetMinigamePairAsync(Guid chooserId, Guid? partnerId)
            => BuzzerController?.SetMinigamePairAsync(chooserId, partnerId) ?? Task.FromResult(false);

        internal void SubscribeMinigameEvents(BuzzerController? ctrl)
        {
            if (ctrl == null)
                return;

            UnsubscribeMinigameEvents(ctrl);
            ctrl.EventBus.MinigameBegun += OnMinigameBegun;
            ctrl.EventBus.MinigameSubmitted += OnMinigameSubmitted;
            ctrl.EventBus.MinigameRoundClosed += OnMinigameRoundClosed;
        }

        internal void UnsubscribeMinigameEvents(BuzzerController? ctrl)
        {
            if (ctrl == null)
                return;

            ctrl.EventBus.MinigameBegun -= OnMinigameBegun;
            ctrl.EventBus.MinigameSubmitted -= OnMinigameSubmitted;
            ctrl.EventBus.MinigameRoundClosed -= OnMinigameRoundClosed;
        }

        /// <summary>Was die Liveübersicht zu einer Abgabe zeigt - je Art; Geheimes bleibt „abgegeben“.</summary>
        private static string Beschreibe(object wert) => wert switch
        {
            ReactionAttempt versuch => ReaktionEvaluator.Describe(versuch),
            TippsprintStand stand => TippsprintEvaluator.Describe(stand.Tipps),
            TauziehenZug zug => TippsprintEvaluator.Describe(zug.Tipps),
            StoppuhrVersuch stopp => StoppuhrEvaluator.Describe(stopp),
            ZockerAusstieg aus => $"bei {ZockerEvaluator.Text(aus.Multiplikator)} ausgestiegen",
            KopfrechnenAntwort antwort => KopfrechnenEvaluator.Describe(antwort.Stand),
            BlitzrundeFortschritt fortschritt => $"{fortschritt.Beantwortet} beantwortet",
            BuchstabensalatVersuch versuch => versuch.Richtig ? $"Begriff {versuch.Begriff} gelöst" : "daneben",
            ErklaerbaerVersuch versuch => versuch.Richtig ? "Begriff erraten" : "daneben",
            BluffAbgabe bluff => bluff.Phase == 1 ? "Bluff abgegeben" : "gewählt",
            KartoffelAntwort antwort => antwort.Richtig ? "richtig – gibt gleich weiter" : "daneben",
            KartoffelWeitergabe => "hat weitergegeben",
            MalerZug or MalerNachgeladen => "malt",
            FarbfolgeStand stand => FarbfolgeEvaluator.Describe(stand) + (stand.Fertig ? " – fertig" : string.Empty),
            StaffelAntwort staffel => staffel.Richtig ? $"Teil {staffel.Teil} gelöst" : $"Teil {staffel.Teil} daneben: {staffel.Text}",
            MemoryZug zug => $"{zug.Stand.Paare} {(zug.Stand.Paare == 1 ? "Paar" : "Paare")}" + (zug.Stand.Fertig != null ? " – fertig" : string.Empty),

            // M35 C2: geheime Wahlen bleiben auch hier „abgegeben" - der Beamer loest sie auf.
            ProxyChosen { Vertreter.Gelost: true } or ProxiesComplete { Zuletzt.Gelost: true } => "hat gelost",
            PlayerChosen or WheelTargetChosen or ProxyChosen or ProxiesComplete => "hat gewählt",
            _ => "abgegeben",
        };

        public async void OnMinigameBegun()
        {
            try
            {
                await RunOnUiAsync(() =>
                {
                    // Bis der Oberflaechen-Thread dran ist, kann die Runde zu oder wiederholt sein - dann meldet sich die neue selbst.
                    if (MinigameState is { Phase: MinigamePhase.Running, WithholdsStart: false })
                        MinigameBegun?.Invoke();
                });
            }
            catch (Exception ex)
            {
                ExceptionManager.HandleException(ex);
            }
        }

        public async void OnMinigameSubmitted(MinigameSubmission abgabe)
        {
            try
            {
                // P13-2 (wie P12-1): kam „Runde wiederholen“ oder „Runde zurücksetzen“ vor dem Oberflächen-Thread dran, gehört die
                // Abgabe weder in die Liveübersicht noch ins laufende Spiel.
                await RunOnUiAsync(async () =>
                {
                    if (MinigameState is { } spiel && !spiel.IstLaufend(abgabe.Lauf))
                        return;

                    TrackInput(abgabe.Player.Id, Beschreibe(abgabe.Value));

                    if (MinigameSubmitted != null)
                        await MinigameSubmitted.Invoke(abgabe);
                });
            }
            catch (Exception ex)
            {
                ExceptionManager.HandleException(ex);
            }
        }

        public async void OnMinigameRoundClosed(MinigameRoundClosed runde)
        {
            try
            {
                await RunOnUiAsync(async () =>
                {
                    // P13-2: das Ende einer verworfenen Runde wird nicht gewertet.
                    if (MinigameRoundClosed != null && MinigameState?.IstGueltig(runde.Lauf) != false)
                        await MinigameRoundClosed.Invoke(runde);
                });
            }
            catch (Exception ex)
            {
                ExceptionManager.HandleException(ex);
            }
        }
    }
}
