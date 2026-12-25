using LocalBuzzer.Service.Base.States.Minispiele;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions.Minispiele;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Logic.Statistics;
using Quizzer.Views.BuzzerViews;
using Quizzer.Views.GameViews.Sub;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.GameViews.Minispiele
{
    /// <summary>
    /// Minispiel-Teil des Spielablaufs (M35 B3): der Spielleiter startet, wiederholt und bricht ab
    /// (E1), die geschlossenen Runden werden gewertet und auf Beamer und Spielerkarte gebracht.
    /// Was eine Art ausmacht, steht in ihrer Strategie unter <c>Minispiele/</c> (M35 C2).
    /// </summary>
    public sealed class MinispielSteuerung : UcViewModelBase
    {
        private readonly IMinispielFenster fenster;

        internal MinispielSteuerung(IMinispielFenster fenster)
        {
            this.fenster = fenster;
            Spielerwahl = new Spielerwahl(this);
            Bluff = new BluffStreichliste(this);
            Erklaerbaer = new ErklaerbaerHilfe(this);
            Hochstapler = new HochstaplerHilfe(this);
            Staffel = new StaffelEingriff(this);
            Stellvertreter = new StellvertreterAuslosung(this);
        }

        /// <summary>Wer fordert und gegen wen - bei den Arten mit Spielerwahl.</summary>
        public Spielerwahl Spielerwahl { get; }

        /// <summary>Die Bluffs, die der Spielleiter zwischen den Phasen streicht.</summary>
        public BluffStreichliste Bluff { get; }

        /// <summary>Der Begriff bei Erklaerbaer und Montagsmaler und „Verraten".</summary>
        public ErklaerbaerHilfe Erklaerbaer { get; }

        /// <summary>Wer der Hochstapler ist - nur beim Spielleiter.</summary>
        public HochstaplerHilfe Hochstapler { get; }

        /// <summary>„Gelten lassen" und „Weitergeben" bei der Staffel.</summary>
        public StaffelEingriff Staffel { get; }

        /// <summary>„Offene Teams auslosen" beim Stellvertreter-Duell.</summary>
        public StellvertreterAuslosung Stellvertreter { get; }

        internal GameGridCoordinate? Coordinate => fenster.Coordinate;

        internal QuestionBase? Question => fenster.Question;

        internal BuzzerControlsViewModel? BuzzerControlsViewModel => fenster.BuzzerControlsViewModel;

        internal PlayersResultViewModel? PlayersResultViewModel => fenster.PlayersResultViewModel;

        /// <summary>Was „richtig" in diesem Feld gerade bringt.</summary>
        internal int Feldpunkte => fenster.PointsNowRight;

        internal Task OpenResultsAsync() => fenster.OpenResultsAsync();

        internal const string MinispielCaption = "Minispiel";

        /// <summary>„Runde n von m", danach die Zeiten - fuer Beamer und Spielleiter dasselbe Objekt.</summary>
        public ReaktionAnzeige Reaktion { get; } = new();

        public MinigameQuestion? Minispiel => Question as MinigameQuestion;

        private MinispielAblauf? ablauf;

        /// <summary>Die laufende Strategie, ohne eine anzulegen - <c>null</c> vor und nach dem Minispiel.</summary>
        internal MinispielAblauf? Laufend => ablauf;

        /// <summary>Die Strategie der laufenden Art - wechselt die Frage die Art, gilt eine neue.</summary>
        internal MinispielAblauf Ablauf
            => ablauf is { } bisher && bisher.Art == Minispiel?.Kind
                ? bisher
                : ablauf = MinispielAblauf.Fuer(Minispiel?.Kind, this);

        /// <summary>Die Knoepfe des Minispiels - nur, wenn die Frage im Minispiel-Rahmen laeuft.</summary>
        public Visibility SteuerungVisibility
            => !fenster.VorphaseLaeuft && fenster.CurrentBuzzerLayout == BuzzerControlsLayout.Minigame ? Visibility.Visible : Visibility.Collapsed;

        private AsyncRelayCommand? startMinigameRoundCommand;
        private AsyncRelayCommand? repeatMinigameRoundCommand;
        private AsyncRelayCommand? abortMinigameCommand;

        public ICommand StartMinigameRoundCommand
            => startMinigameRoundCommand ??= new AsyncRelayCommand(_ => StartMinispielRundeAsync(), _ => !RundeGebucht && StartGesperrtWeil == null);

        public ICommand RepeatMinigameRoundCommand
            => repeatMinigameRoundCommand ??= new AsyncRelayCommand(_ => WiederholeMinispielRundeAsync(), _ => !RundeGebucht && WiederholenGesperrtWeil == null);

        /// <summary>
        /// R4-1: nach einer gebuchten Runde bucht ein Wiederholen ein zweites Mal aus derselben Zelle - gesperrt, bis die Wertung
        /// zurückgenommen ist. Die Rücknahme geht über das Spielfenster; die neu geöffnete Zelle hat dann nichts gebucht.
        /// </summary>
        private bool RundeGebucht => PlayersResultViewModel?.HatGebucht == true;

        public string RepeatMinigameRoundToolTip => RundeGebucht
            ? "Diese Runde ist schon gebucht – ein Wiederholen buchte sie ein zweites Mal. Erst die Wertung zurücknehmen: "
              + "Frage schließen, „Letzte Wertung zurücknehmen“, Zelle neu öffnen."
            : WiederholenGesperrtWeil ?? "Spielt die laufende oder zuletzt gespielte Runde neu. Ihre bisherigen Zeiten zählen nicht mehr.";

        /// <summary>P3-1: „Runde zurücksetzen“ stellt das Minispiel auf Anfang - ein neuer Start buchte dann wie R4-1 ein zweites Mal.</summary>
        public string StartMinigameRoundToolTip => RundeGebucht
            ? "Diese Runde ist schon gebucht – ein neuer Start buchte sie ein zweites Mal. Erst die Wertung zurücknehmen: "
              + "Frage schließen, „Letzte Wertung zurücknehmen“, Zelle neu öffnen."
            : StartGesperrtWeil ?? "Startet die nächste Runde auf allen Telefonen. Nach der letzten Runde geht nichts mehr – dann wiederholen oder abschließen.";

        private const string MinispielAbgebrochen = "Das Minispiel ist abgebrochen – es nimmt keine Runde mehr an. "
            + "„Runde zurücksetzen“ stellt es auf Anfang, danach geht es mit „Runde starten“ neu los.";

        /// <summary>P8-2: warum der Server einen Start jetzt ablehnte - <c>null</c>, wenn er ihn annähme (oder kein Minispiel läuft).</summary>
        private string? StartGesperrtWeil => BuzzerControlsViewModel?.MinigameState switch
        {
            null or { CanStartNextRound: true } => null,
            { Aborted: true } => MinispielAbgebrochen,
            { Phase: MinigamePhase.Running } => "Die Runde läuft noch – die nächste startet, wenn diese zu ist.",
            _ => "Alle Runden sind gespielt – „Runde wiederholen“ spielt die letzte neu, sonst die Zelle abschließen.",
        };

        /// <summary>P8-2: warum der Server ein Wiederholen jetzt ablehnte - <c>null</c>, wenn er es annähme.</summary>
        private string? WiederholenGesperrtWeil => BuzzerControlsViewModel?.MinigameState switch
        {
            null or { CanRepeatRound: true } => null,
            { Aborted: true } => MinispielAbgebrochen,
            _ => "Noch ist keine Runde gespielt – erst „Runde starten“.",
        };

        /// <summary>Aus dem Ergebnisfenster nach jeder Buchung: Knopf und Erklärung folgen dem gebuchten Stand.</summary>
        internal void NachBuchung()
        {
            OnPropertyChanged(nameof(RepeatMinigameRoundToolTip));
            OnPropertyChanged(nameof(StartMinigameRoundToolTip));
            CommandManager.InvalidateRequerySuggested();
        }

        public ICommand AbortMinigameCommand
            => abortMinigameCommand ??= new AsyncRelayCommand(_ => BrecheMinispielAbAsync(), _ => !MinispielVorbei);

        /// <summary>
        /// P6-3: nach dem Ende änderte ein Abbruch nur die Anzeige (Beamer, Telefon, zweites Bewertungsfenster) und nahm am Server
        /// „Runde wiederholen“ weg - Buchung und Vorschläge blieben. Deshalb gesperrt; eine Wiederholung öffnet ihn wieder.
        /// </summary>
        private bool MinispielVorbei => BuzzerControlsViewModel?.MinigameState?.Phase == MinigamePhase.Finished;

        public string AbortMinigameToolTip => MinispielVorbei
            ? "Das Minispiel ist schon zu Ende – ein Abbruch änderte an der Wertung nichts mehr, nur die Anzeige. "
              + "Was gilt, steht auf den Spielerkarten; „Runde wiederholen“ spielt die letzte Runde neu."
            : "Beendet das Minispiel sofort. Die laufende Runde zählt nicht, gespielte Runden bleiben als Vorschlag.";

        /// <summary>Nach jedem Wechsel der Phase: der Abbruch folgt ihr.</summary>
        private void NachMinispielPhase()
        {
            OnPropertyChanged(nameof(AbortMinigameToolTip));
            OnPropertyChanged(nameof(StartMinigameRoundToolTip));
            OnPropertyChanged(nameof(RepeatMinigameRoundToolTip));
            CommandManager.InvalidateRequerySuggested();
        }

        /// <summary>Stellt den Rahmen am Server auf diese Frage ein - vor dem Ausspielen.</summary>
        internal void PrepareMinigame()
        {
            ablauf?.Beende();
            ablauf = null;

            if (Minispiel is not { } frage || BuzzerControlsViewModel == null)
                return;

            var titel = MinigameProfiles.TryFor(frage.Kind, out var art) ? art.DisplayName : MinispielCaption;

            // Eine Art ohne Runden spielt ihre feste oder aus Zeilen und Mitspielern gerechnete Zahl, was auch immer in der Spalte steht.
            var runden = art?.RoundsOf(frage, MinispielSpieler().Count) ?? Math.Max(1, frage.Rounds);

            BuzzerControlsViewModel.SetMinigameInfo(new MinigameSetup(
                frage.Kind, titel, MinigameProfiles.RulesFor(frage, Coordinate?.Game), runden, DurationSeconds: frage.DurationSeconds,
                TriggerPlayerId: Spielerwahl.AusloeserVon(Coordinate?.Game), Variant: frage.Variant, Content: MinispielInhalt.Zeilen(frage),
                TeamScoring: Coordinate?.Game?.TeamMinigameScoring ?? TeamMinigameScoring.Average));
            Spielerwahl.BereiteVor();
            BuzzerControlsViewModel.MinigameRoundClosed = OnMinigameRoundClosedAsync;
            BuzzerControlsViewModel.MinigameSubmitted = OnMinigameSubmittedAsync;
            BuzzerControlsViewModel.MinigameBegun = () => Ablauf.Beginnt();
            BuzzerControlsViewModel.MinigameReset = OnMinigameReset;

            minispielBereit = $"{titel} · {runden} {(runden == 1 ? "Runde" : "Runden")} – gleich geht es los";
            Reaktion.Zeige(minispielBereit);
        }

        private string minispielBereit = string.Empty;

        /// <summary>"Runde zuruecksetzen" stellt das Minispiel am Server auf Anfang - hier ebenso.</summary>
        private void OnMinigameReset()
        {
            Ablauf.SetzeZurueck();
            Reaktion.Zeige(minispielBereit);
            NachMinispielPhase();
        }

        internal async Task StartMinispielRundeAsync()
        {
            if (RundeGebucht || !Spielerwahl.PaarBereit())
                return;

            if (BuzzerControlsViewModel == null || !await BuzzerControlsViewModel.StartMinigameRoundAsync())
                return;

            NachMinispielPhase();
            Klang.Buzzer(); // V5: Start einer Runde
            ZeigeLaeuft();
        }

        /// <summary>Spielt die laufende oder letzte Runde neu (E1) - ihre Zeiten zaehlen nicht mehr.</summary>
        internal async Task WiederholeMinispielRundeAsync()
        {
            var runde = BuzzerControlsViewModel?.MinigameState?.Round ?? 0;

            if (RundeGebucht || BuzzerControlsViewModel == null || !await BuzzerControlsViewModel.RepeatMinigameRoundAsync())
                return;

            Ablauf.Wiederhole(runde);
            NachMinispielPhase();

            Klang.Buzzer();
            ZeigeLaeuft();
        }

        /// <summary>Bricht ab (E1): die laufende Runde zaehlt nicht, gespielte bleiben als Vorschlag.</summary>
        internal async Task BrecheMinispielAbAsync()
        {
            if (BuzzerControlsViewModel == null || MinispielVorbei)
                return;

            if (!UserPrompt.Confirm(
                    "Minispiel abbrechen? Die laufende Runde zählt nicht; die schon gespielten Runden "
                    + "bleiben als Vorschlag auf den Spielerkarten.", MinispielCaption))
                return;

            await BuzzerControlsViewModel.AbortMinigameAsync();
        }

        /// <summary>Eine Runde ist zu (oder abgebrochen): werten, Tafel an den Beamer, Ton.</summary>
        internal async Task OnMinigameRoundClosedAsync(MinigameRoundClosed runde)
        {
            Ablauf.RundeZu(runde);
            NachMinispielPhase();

            Ablauf.TonZu(runde); // V5: Ergebnis, je Art

            if (!runde.Finished)
                return;

            await OpenResultsAsync();
            await PruefeRekordAsync(); // M37 E02: erst nach dem Bewertungsfenster - die Ansage haelt nichts an
        }

        /// <summary>
        /// „Neuer Rekord!" am Beamer (M37 E02): am Ende eines Minispiels gehen die Messwerte der Karten gegen die Bestenliste
        /// der lokalen Datenbank ohne diese Zelle - des Abends und aller Zeiten. Das Bewertungsfenster ist da schon offen,
        /// die Ansage haelt nichts an; sie steht auf der Tafel, die Beamer und Spielleiter teilen.
        /// </summary>
        private async Task PruefeRekordAsync()
        {
            if (Coordinate is not { } zelle || Minispiel is not { } frage || PlayersResultViewModel is not { } karten)
                return;

            var messwerte = karten.PlayerResultContextList
                .Where(k => k.Bestwert.Messwert.HasValue)
                .ToDictionary(k => k.Player.Id, k => k.Bestwert.Messwert.GetValueOrDefault());

            // Arten ohne Bestwert melden keine Messwerte - dann fragt auch keiner die Datenbank.
            if (messwerte.Count == 0)
                return;

            List<LeaderboardRow> bisher;
            using (var ctrl = new QuestionResultsController())
                bisher = await ctrl.BestenlistenZeilenAsync();

            var rekorde = Rekordpruefung.Pruefe(bisher, messwerte, new RekordZelle(zelle.GameId, zelle.Id, frage.Kind, frage.Variant));
            var namen = MinispielSpieler().ToDictionary(s => s.Id, s => s.Name);

            if (Rekordpruefung.Ansage(rekorde, id => namen.GetValueOrDefault(id, "?")) is not { } ansage)
                return;

            Reaktion.ZeigeRekord(ansage);
            Klang.Rekord();
        }

        /// <summary>Eine Abgabe ist angenommen - der Tippsprint treibt damit sein Rennen am Beamer.</summary>
        internal Task OnMinigameSubmittedAsync(MinigameSubmission abgabe)
        {
            Ablauf.Abgabe(abgabe);
            return Task.CompletedTask;
        }

        /// <summary>Was waehrend der Runde am Beamer steht - je Art.</summary>
        internal void ZeigeLaeuft() => Ablauf.ZeigeLaeuft();

        /// <summary>Was auf den Telefonen liegt, hat gewechselt - die Knoepfe kommen oder gehen.</summary>
        internal void MeldeTelefonlayout() => OnPropertyChanged(nameof(SteuerungVisibility));

        internal List<(Guid Id, string Name)> MinispielSpieler()
            => PlayersResultViewModel?.PlayerResultContextList
                   .Select(k => (k.Player.Id, k.Player.CalculatedDisplayName)).ToList()
               ?? [];

        internal void ClearMinigame()
        {
            ablauf?.Beende();
            ablauf = null;
            Reaktion.Zeige(string.Empty);

            if (BuzzerControlsViewModel == null)
                return;

            BuzzerControlsViewModel.MinigameRoundClosed = null;
            BuzzerControlsViewModel.MinigameSubmitted = null;
            BuzzerControlsViewModel.MinigameBegun = null;
            BuzzerControlsViewModel.MinigameReset = null;
        }
    }
}
