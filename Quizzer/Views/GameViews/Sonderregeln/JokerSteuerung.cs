using LocalBuzzer.Service.Base.States.Minispiele;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Views.StaticRessources;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.GameViews.Sonderregeln
{
    /// <summary>
    /// Joker-Runde vor einer gewoehnlichen Frage (M35 C7b): sie oeffnet von selbst, wenn ein Mitspieler einen offenen
    /// Joker haelt und die Zelle weder Sonderregel noch Minispiel traegt - eine Teamregel darf sie tragen (M37 T5).
    /// Sie laeuft im Minispiel-Rahmen wie die Vorphase einer Sonderregel; beim Schliessen wird sofort eingeloest,
    /// danach wirken Doppelt und Schutz als Vorschlag auf der Karte (E1) und die Sperre ueber die Antwortsperre.
    /// <para>
    /// Eine eigene Klasse statt einer Teildatei des Fragefensters (AP11): was sie vom Fenster braucht, steht in
    /// <see cref="IJokerFenster"/>. Was ein Joker bewirkt, rechnet <see cref="JokerAblauf"/>; hier steht nur der Ablauf.
    /// </para>
    /// </summary>
    public sealed class JokerSteuerung : UcViewModelBase
    {
        private readonly IJokerFenster fenster;
        private bool rundeGespielt;
        private bool sperreAufgehoben;
        private AsyncRelayCommand? sperreAufhebenCommand;

        internal JokerSteuerung(IJokerFenster fenster) => this.fenster = fenster;

        /// <summary>Die Joker dieser Zelle; <c>null</c> ohne und nach dem Verlassen der Frage.</summary>
        internal JokerAblauf? Ablauf { get; private set; }

        /// <summary>Die Joker dieser Zelle, sobald sie wirken - <c>null</c>, solange die Runde laeuft.</summary>
        internal JokerAblauf? Wirksam => Ablauf is { Zu: true } ablauf ? ablauf : null;

        /// <summary>Woher die Joker des Spiels kommen.</summary>
        internal Func<Guid, Task<List<PlayerJoker>>> Laden { get; set; } = LadeAsync;

        /// <summary>Wie die Wahlen eingeloest werden - ein Test setzt eine Stoerung ein (A10).</summary>
        internal Func<IReadOnlyList<JokerRedemption>, Task<List<PlayerJoker>>> Einloesen { get; set; } = LoeseEinAsync;

        /// <summary>
        /// Startet die Joker-Runde, wenn es eine gibt. <c>true</c>: die Frage geht erst danach auf die Telefone. Sind
        /// nur schon eingeloeste Joker da (Zelle erneut geoeffnet), wirken sie ohne Runde.
        /// </summary>
        internal async Task<bool> StarteRundeAsync()
        {
            if (rundeGespielt || fenster.Coordinate is not { IsDone: false } zelle || fenster.Question is not { } frage
                || QuestionTypeProfiles.For(frage.Typ).HasOwnFlow
                || (zelle.SpecialRule != CellSpecialRule.None && !fenster.IstTeamregel) // M37 E4: das Finale im Teamspiel nicht
                || fenster.BuzzerControlsViewModel is not { MinigameState: not null } steuerung)
                return false;

            rundeGespielt = true;

            if (await ErstelleAblaufAsync(zelle) is not { } ablauf)
                return false;

            Ablauf = ablauf;

            if (!ablauf.HatRunde)
            {
                ablauf.Schliesse([]);
                await WendeAnAsync();
                return false;
            }

            fenster.VorphaseLaeuft = true;
            steuerung.SetMinigameInfo(ablauf.Setup());
            steuerung.MinigameRoundClosed = OnRundeZuAsync;
            steuerung.MinigameSubmitted = OnAbgabeAsync;
            Zeige();

            await steuerung.ResetRoundAsync(BuzzerControlsLayout.Minigame);
            await steuerung.StartMinigameRoundAsync();

            // Erst jetzt: das Ausspielen oben setzt selbst zurueck.
            steuerung.MinigameReset = OnRundeReset;
            fenster.TelefonlayoutGeaendert();
            return true;
        }

        /// <summary>Liest die Joker; <c>null</c> ohne Joker oder bei einer Stoerung - dann gibt es keine Runde, und das wird gesagt.</summary>
        private async Task<JokerAblauf?> ErstelleAblaufAsync(GameGridCoordinate zelle)
        {
            var namen = fenster.Karten.ToDictionary(k => k.Player.Id, k => k.Player.CalculatedDisplayName);

            try
            {
                var ablauf = new JokerAblauf(await Laden(zelle.GameId), zelle.Id, namen, fenster.Publikum.KannGefragtWerden(fenster.Question));
                return ablauf.HatRunde || ablauf.HatEingeloeste ? ablauf : null;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                UserPrompt.Inform("Die Joker dieses Spiels ließen sich nicht lesen – diese Frage läuft ohne Joker-Runde.", "Joker");
                return null;
            }
        }

        /// <summary>Die Runde ist zu: sofort einloesen und schreiben, dann wirken lassen, dann die Frage.</summary>
        internal async Task OnRundeZuAsync(MinigameRoundClosed runde)
        {
            if (Ablauf is not { } ablauf || !fenster.VorphaseLaeuft || fenster.Coordinate is not { } zelle)
                return;

            var neu = await EinloesenOderMeldenAsync(ablauf.Einloesungen(runde.Submissions, zelle.GameId, zelle.Id));

            // V12: erst jetzt erfahren die Telefone, was gilt - eine hier abgelehnte Wahl stand sonst kurz als eingesetzt da.
            if (Ablauf == ablauf && fenster.BuzzerControlsViewModel is { } steuerung)
                await steuerung.ConfirmJokersAsync(neu.Select(j => j.Id).ToList());

            // R5-6: das Fenster schloss während des Einlösens - die Frage ist ohne Wertung verlassen, die Joker gehen wieder auf.
            if (Ablauf != ablauf)
            {
                await GibFreiAsync(zelle, neu.Select(j => j.Id).ToList());
                return;
            }

            ablauf.Schliesse(neu);
            fenster.VorphaseLaeuft = false;
            fenster.LoeseVorphase();
            await WendeAnAsync();

            fenster.TelefonlayoutGeaendert();
            await fenster.SpieleFrageAusAsync();
        }

        /// <summary>Fail closed (A10): scheitert das Schreiben, gilt kein Joker - und der Spielleiter erfaehrt, dass es eine Stoerung war.</summary>
        private async Task<List<PlayerJoker>> EinloesenOderMeldenAsync(IReadOnlyList<JokerRedemption> einloesungen)
        {
            if (einloesungen.Count == 0)
                return [];

            try
            {
                return await Einloesen(einloesungen);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                UserPrompt.Inform("Die Joker dieser Frage ließen sich nicht speichern – sie gelten nicht und bleiben offen.", "Joker");
                return [];
            }
        }

        private static async Task<List<PlayerJoker>> LadeAsync(Guid spiel)
        {
            using var ctrl = new PlayerJokersController();
            return await ctrl.GetForGameAsync(spiel);
        }

        /// <summary>Loest ein, was der Controller selbst zulaesst (zweiter Riegel), schreibt sofort und liest es zurueck.</summary>
        private static async Task<List<PlayerJoker>> LoeseEinAsync(IReadOnlyList<JokerRedemption> einloesungen)
        {
            var jetzt = DateTimeOffset.Now;
            var angenommen = new HashSet<Guid>();

            using var ctrl = new PlayerJokersController();

            foreach (var einloesung in einloesungen)
            {
                if (await ctrl.RedeemAsync(einloesung, jetzt) == JokerRedeemOutcome.Redeemed)
                    angenommen.Add(einloesung.JokerId);
            }

            await ctrl.SaveChangesAsync();

            return angenommen.Count == 0 ? [] : (await ctrl.GetForGameAsync(einloesungen[0].GameId)).Where(j => angenommen.Contains(j.Id)).ToList();
        }

        /// <summary>Karten, Beamer und Antwortsperre folgen den eingeloesten Jokern.</summary>
        private async Task WendeAnAsync()
        {
            if (Wirksam is not { } ablauf)
                return;

            Zeige();
            fenster.Publikum.LasseAnsehen(ablauf.Publikumsfrager);

            foreach (var karte in fenster.Karten)
                karte.SonderregelGeaendert();

            fenster.WerteSonderregel();

            if (ablauf.Antwortende(fenster.Karten.Select(k => k.Player.Id)) is { } antwortende && fenster.BuzzerControlsViewModel is { } steuerung)
                await steuerung.SetAnswerersAsync(antwortende, ablauf.Sperrsaetze);

            OnPropertyChanged(nameof(SperreVisibility));
        }

        private Task OnAbgabeAsync(MinigameSubmission abgabe)
        {
            Zeige(fenster.BuzzerControlsViewModel?.MinigameState?.Rules?.CurrentSubmissions.Count ?? 0);
            return Task.CompletedTask;
        }

        /// <summary>„Runde zuruecksetzen" in der Joker-Runde: sie beginnt neu, eine Wahl davor zaehlt nicht.</summary>
        private void OnRundeReset() => _ = NeustartAsync();

        private async Task NeustartAsync()
        {
            try
            {
                if (fenster.VorphaseLaeuft && fenster.BuzzerControlsViewModel is { } steuerung)
                    await steuerung.StartMinigameRoundAsync();

                Zeige();
            }
            catch (Exception ex)
            {
                ExceptionManager.HandleException(ex);
            }
        }

        /// <summary>Beamer und Spielleiter: wie viele entschieden haben - nie, was; danach, wer welchen Joker setzt.</summary>
        private void Zeige(int entschieden = 0)
        {
            if (Ablauf is not { } ablauf)
                return;

            var stand = fenster.VorphaseLaeuft
                ? $"Joker-Runde: {entschieden} von {ablauf.Halter} haben entschieden"
                : ablauf.Hinweis.Length > 0 ? "Joker-Runde zu" : "Joker-Runde zu – kein Joker im Spiel";

            fenster.Sonderregel.Zeige(JokerAblauf.Titel, JokerAblauf.Regeltext, stand, fenster.VorphaseLaeuft, ablauf.Hinweis, JokerAblauf.Bereich);
        }

        // --- Der Spielleiter hebt eine Joker-Sperre auf (E1) ---

        public Visibility SperreVisibility
            => Wirksam is { Gesperrte.Count: > 0 } && !sperreAufgehoben ? Visibility.Visible : Visibility.Collapsed;

        public ICommand SperreAufhebenCommand => sperreAufhebenCommand ??= new AsyncRelayCommand(_ => HebeSperreAufAsync());

        internal async Task HebeSperreAufAsync()
        {
            if (fenster.BuzzerControlsViewModel is not { } steuerung || Wirksam is not { } ablauf || SperreVisibility != Visibility.Visible)
                return;

            if (!await fenster.HebeSperreInTeamregelAufAsync(ablauf.Gesperrte))
                await steuerung.SetAnswerersAsync(null);

            sperreAufgehoben = true;
            OnPropertyChanged(nameof(SperreVisibility));
        }

        // --- Die Frage wird verlassen ---

        /// <summary>
        /// Verlaesst der Spielleiter die Frage ohne Wertung (Fenster zu, ohne Bewertung auf einer Karte, ohne Buchung seit dem
        /// Oeffnen - R5-1 - und ohne abgeschlossene Zelle), gehen die hier eingeloesten Joker wieder auf. Die Sperre gilt nur dieser Frage.
        /// </summary>
        internal async Task RaeumeAufAsync()
        {
            if (Ablauf is not { } ablauf || fenster.Coordinate is not { } zelle)
                return;

            Ablauf = null;

            if (ablauf.Gesperrte.Count > 0)
                fenster.BuzzerControlsViewModel?.ClearAnswerers();

            if (ablauf.NeuEingeloest.Count == 0 || fenster.IstGewertet)
                return;

            await GibFreiAsync(zelle, ablauf.NeuEingeloest);
        }

        private static async Task GibFreiAsync(GameGridCoordinate zelle, IReadOnlyList<Guid> jokerIds)
        {
            if (jokerIds.Count == 0)
                return;

            try
            {
                using var ctrl = new PlayerJokersController();
                await ctrl.ReleaseAsync(zelle.Id, jokerIds);
                await ctrl.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                ExceptionManager.HandleException(ex);
            }
        }
    }
}
