using LocalBuzzer.Service.Base.States.Minispiele;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Minispiele;
using Quizzer.DataModels.Questions.Sonderregeln;
using Quizzer.Views.BuzzerViews;
using Quizzer.Views.GameViews.Minispiele;
using Quizzer.Views.GameViews.Sub;
using Quizzer.Views.GameViews.Teamregeln;
using Quizzer.Views.StaticRessources;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views.GameViews.Sonderregeln
{
    /// <summary>
    /// Sonderregel der Zelle (M35 C3): erst die Vorphase am Telefon (im Minispiel-Rahmen), dann die
    /// gewoehnliche Frage; danach rechnet die Regel die Bewertung auf der Spielerkarte um (E1, E2). Was eine
    /// Regel ausmacht, steht in ihrer Strategie unter <c>Sonderregeln/</c>.
    /// </summary>
    public sealed class SonderregelSteuerung : UcViewModelBase
    {
        private readonly IRegelFenster fenster;

        internal SonderregelSteuerung(IRegelFenster fenster)
        {
            this.fenster = fenster;
            Finale = new FinaleAufloesung(this, fenster);
            Team = new TeamregelSteuerung(this, fenster);
            Beratungszeit = new Beratungszeit(this, fenster);
            GleichGedacht = new GleichGedachtListe(this);
            TeamAbstimmung = new TeamAbstimmungListe(this, fenster);
        }

        /// <summary>Das Finale: einer nach dem anderen wird aufgedeckt.</summary>
        public FinaleAufloesung Finale { get; }

        /// <summary>Wer an einer Teamregel spricht.</summary>
        internal TeamregelSteuerung Team { get; }

        /// <summary>Die Uhr der Teamberatung.</summary>
        internal Beratungszeit Beratungszeit { get; }

        /// <summary>Die Gruppen bei „Gleich gedacht" zum Zusammenlegen.</summary>
        public GleichGedachtListe GleichGedacht { get; }

        /// <summary>Die Gleichstaende der Team-Abstimmung zum Entscheiden.</summary>
        public TeamAbstimmungListe TeamAbstimmung { get; }

        private GameGridCoordinate? Coordinate => fenster.Coordinate;

        private QuestionBase? Question => fenster.Question;

        private BuzzerControlsViewModel? BuzzerControlsViewModel => fenster.BuzzerControlsViewModel;

        private IEnumerable<PlayerResultContext> Karten => fenster.Karten;

        private JokerSteuerung Joker => fenster.Joker;

        /// <summary>Ob das Spiel dieser Zelle ein Teamspiel ist - danach richtet sich, welche Regeln gespielt werden.</summary>
        private bool Teamspiel => Coordinate?.Game?.IsTeamGame == true;

        /// <summary>Die Regel dieser Zelle, sobald sie steht; <c>null</c> ohne.</summary>
        internal SonderregelAblauf? Regel => sonderregel;

        /// <summary>Titel, Regeltext und Stand der Vorphase - fuer Beamer und Spielleiter dasselbe Objekt.</summary>
        public SonderregelAnzeige Anzeige { get; } = new();

        private SonderregelAblauf? sonderregel;
        private bool vorphaseGespielt;

        /// <summary>Die Vorphase laeuft - die Telefone zeigen sie, die Frage kommt danach.</summary>
        internal bool VorphaseLaeuft { get; set; }

        private AsyncRelayCommand? closeVorphaseCommand;

        public ICommand CloseVorphaseCommand
            => closeVorphaseCommand ??= new AsyncRelayCommand(_ => SchliesseVorphaseAsync());

        /// <summary>
        /// Der Schritt nach jeder Bewertung (M35 C3b): die Regel bekommt die Bewertungen <b>aller</b> Karten der
        /// Zelle und legt je Karte ihren Vorschlag ab (E1) - Wette und Kopfgeld haengen an fremden Bewertungen.
        /// </summary>
        internal void WerteSonderregel()
        {
            if (ZellenWertung() is not { } werte)
                return;

            var karten = Karten.ToList();
            var eingaenge = karten.ToDictionary(k => k.Player.Id, k => k.SonderregelEingang);
            var vorschlaege = werte(eingaenge);

            foreach (var karte in karten)
                karte.UebernimmSonderregel(vorschlaege.GetValueOrDefault(karte.Player.Id));

            fenster.PunkteGeaendert();
        }

        /// <summary>Was die Regel aus dieser Bewertung machte, ohne sie zu setzen; <c>null</c>: sie greift nicht (M82).</summary>
        internal int? Vorschau(PlayerResultContext karte, RatingKind bewertung, int grundwert)
        {
            if (ZellenWertung() is not { } werte)
                return null;

            var eingaenge = Karten.ToDictionary(k => k.Player.Id, k => k.SonderregelEingang);
            eingaenge[karte.Player.Id] = karte.SonderregelEingang with { Bewertung = bewertung, Grundwert = grundwert };

            return werte(eingaenge).GetValueOrDefault(karte.Player.Id)?.Punkte;
        }

        /// <summary>Wer unter der Sonderregel antwortet; leer ohne Regel und an einer Teamregel, denn dort teilt das Team die Punkte.</summary>
        internal IReadOnlyList<PlayerResultContext> Antwortende
            => sonderregel is { VorphaseZu: true } regel && Team.Regel is null
                ? [.. Karten.Where(k => regel.Antwortende?.Contains(k.Player.Id) ?? true)]
                : [];

        /// <summary>Setzt die Regel dieser Zelle - aus der Vorphase oder, im Test, von aussen.</summary>
        internal void SetzeSonderregel(SonderregelAblauf regel)
        {
            sonderregel = regel;
            vorphaseGespielt = true;
        }

        /// <summary>Was der Spieler in der Vorphase abgegeben hat - fuer seine Karte.</summary>
        internal string SonderregelAbgabe(Guid spieler)
            => Team.Regel is { } team ? Team.Abgabe(team, spieler) : sonderregel?.Abgabe(spieler) ?? Joker.Ablauf?.Abgabe(spieler) ?? string.Empty;

        /// <summary>
        /// Startet die Vorphase, wenn die Zelle eine gespielte Regel traegt. <c>true</c>: die Frage geht
        /// erst nach der Vorphase auf die Telefone. Eine gespielte Zelle spielt keine Vorphase mehr. Eine Regel
        /// ohne Vorphase (Kopfgeld, M35 C3b) steht sofort, und die Frage geht gleich auf die Telefone.
        /// </summary>
        internal async Task<bool> StarteVorphaseAsync()
        {
            if (vorphaseGespielt || Coordinate is not { IsDone: false } zelle || BuzzerControlsViewModel == null
                || !SpecialRuleProfiles.Applies(zelle, Question, Teamspiel) || SonderregelFabrik(zelle.SpecialRule) is not { } regel)
                return false;

            SetzeSonderregel(regel);
            var grundlage = Grundlage();
            regel.Oeffne(grundlage);

            if (!regel.HatVorphase)
            {
                regel.Schliesse(new Dictionary<Guid, object>());
                ZeigeVorphase();

                if (regel.ErklaertSichAmStart)
                    Anzeige.ErklaereAmStart();

                foreach (var karte in Karten)
                    karte.SonderregelGeaendert();

                WerteSonderregel();
                return false;
            }

            VorphaseLaeuft = true;

            BuzzerControlsViewModel.SetMinigameInfo(regel.Setup(grundlage));
            BuzzerControlsViewModel.MinigameRoundClosed = OnVorphaseZuAsync;
            BuzzerControlsViewModel.MinigameSubmitted = OnVorphaseAbgabeAsync;
            ZeigeVorphase();

            await BuzzerControlsViewModel.ResetRoundAsync(BuzzerControlsLayout.Minigame);
            await BuzzerControlsViewModel.StartMinigameRoundAsync();

            // Erst jetzt: das Ausspielen oben setzt selbst zurueck.
            BuzzerControlsViewModel.MinigameReset = OnVorphaseReset;
            fenster.TelefonlayoutGeaendert();
            return true;
        }

        private Func<CellSpecialRule, SonderregelAblauf?>? sonderregelFabrik;

        /// <summary>Woher die Regel zur Zelle kommt - nach dem Spiel mit oder ohne Teams (M37 E4); ein Test setzt eine eigene ein.</summary>
        internal Func<CellSpecialRule, SonderregelAblauf?> SonderregelFabrik
        {
            get => sonderregelFabrik ?? (regel => SonderregelAblauf.Fuer(regel, Teamspiel));
            set => sonderregelFabrik = value;
        }

        private VorphaseGrundlage Grundlage()
        {
            var karten = Karten.ToList();

            return new(Coordinate?.CurrentPoints ?? 0,
                karten.ToDictionary(k => k.Player.Id, k => k.Kontostand),
                karten.ToDictionary(k => k.Player.Id, k => k.Player.CalculatedDisplayName),
                Spielerwahl.AusloeserVon(Coordinate?.Game),
                Coordinate is { } zelle ? SpecialRuleProfiles.ShareOf(zelle) : 0,
                Coordinate?.SpecialRuleVariant ?? 0,
                karten.Select(k => k.Player.Id).ToList(),
                Teamspiel ? Team.Aufstellung(karten) : null)
            {
                Minuspunkte = Coordinate?.CurrentMinusPoints ?? 0,
            };
        }

        /// <summary>Der Spielleiter schliesst die Vorphase (E1) - wer nichts abgegeben hat, fuer den greift die Regel nicht.</summary>
        internal async Task SchliesseVorphaseAsync()
        {
            if (VorphaseLaeuft && BuzzerControlsViewModel != null)
                await BuzzerControlsViewModel.CloseRoundAsync(null);
        }

        /// <summary>Die Vorphase ist zu: Abgaben merken, Karten zeigen sie, dann die gewoehnliche Frage.</summary>
        internal async Task OnVorphaseZuAsync(MinigameRoundClosed runde)
        {
            if (sonderregel == null || !VorphaseLaeuft)
                return;

            sonderregel.Schliesse(runde.Submissions);
            VorphaseLaeuft = false;
            LoeseVorphase();
            ZeigeVorphase(runde.Submissions.Count);

            foreach (var karte in Karten)
                karte.SonderregelGeaendert();

            // Was schon ohne Bewertung feststeht (eine verlorene Wette), steht gleich auf den Karten.
            WerteSonderregel();

            fenster.TelefonlayoutGeaendert();
            KandidatenGeaendert();

            await fenster.SpieleFrageAusAsync();
        }

        /// <summary>Gleichstand beim Experten (M35 C3b): unter diesen waehlt der Spielleiter, wer antwortet (E1).</summary>
        public IReadOnlyList<Player> SonderregelKandidaten
            => sonderregel is { VorphaseZu: true, Kandidaten.Count: > 1 } regel
                ? regel.Kandidaten.Select(SpielerVon).OfType<Player>().ToList()
                : [];

        public Visibility SonderregelKandidatVisibility => SonderregelKandidaten.Count > 1 ? Visibility.Visible : Visibility.Collapsed;

        public Player? GewaehlterKandidat
        {
            get => sonderregel?.Antwortende is { Count: 1 } a ? SonderregelKandidaten.FirstOrDefault(p => p.Id == a.First()) : null;
            set
            {
                if (value != null)
                    _ = WaehleKandidatSicherAsync(value.Id);
            }
        }

        /// <summary>Der Spielleiter waehlt unter den Gleichauf: Sperre am Server, Beamer und Karten folgen.</summary>
        internal async Task WaehleKandidatAsync(Guid spieler)
        {
            if (sonderregel == null || !sonderregel.WaehleKandidat(spieler))
                return;

            await SetzeAntwortendeAsync();
            Anzeige.Zeige(sonderregel.Titel, sonderregel.Regeltext, Anzeige.Stand, VorphaseLaeuft, sonderregel.Hinweis);

            foreach (var karte in Karten)
                karte.SonderregelGeaendert();

            WerteSonderregel();
            OnPropertyChanged(nameof(GewaehlterKandidat));
        }

        private async Task WaehleKandidatSicherAsync(Guid spieler)
        {
            try
            {
                await WaehleKandidatAsync(spieler);
            }
            catch (Exception ex)
            {
                ExceptionManager.HandleException(ex);
            }
        }

        private Player? SpielerVon(Guid id)
            => Karten.FirstOrDefault(k => k.Player.Id == id)?.Player;

        private void KandidatenGeaendert()
        {
            OnPropertyChanged(nameof(SonderregelKandidaten));
            OnPropertyChanged(nameof(SonderregelKandidatVisibility));
            OnPropertyChanged(nameof(GewaehlterKandidat));
        }

        private Task OnVorphaseAbgabeAsync(MinigameSubmission abgabe)
        {
            ZeigeVorphase(BuzzerControlsViewModel?.MinigameState?.Rules?.CurrentSubmissions.Count ?? 0);
            return Task.CompletedTask;
        }

        /// <summary>„Runde zuruecksetzen" in der Vorphase: sie beginnt neu, eine Abgabe davor zaehlt nicht.</summary>
        private void OnVorphaseReset()
        {
            _ = NeustartVorphaseAsync();
        }

        private async Task NeustartVorphaseAsync()
        {
            try
            {
                if (VorphaseLaeuft && BuzzerControlsViewModel != null)
                    await BuzzerControlsViewModel.StartMinigameRoundAsync();

                ZeigeVorphase();
            }
            catch (Exception ex)
            {
                ExceptionManager.HandleException(ex);
            }
        }

        private void ZeigeVorphase(int abgegeben = 0)
        {
            if (sonderregel == null)
                return;

            // Wer kein Telefon angemeldet hat, gibt nichts ab - darauf wartet auch der Server nicht.
            var gesamt = Math.Min(sonderregel.Abgebende, Karten.Count(k => k.Player.ConnectionState != PlayerConnection.Unknown));
            var stand = !sonderregel.HatVorphase ? string.Empty
                : VorphaseLaeuft ? $"Vorphase: {abgegeben} von {gesamt} abgegeben"
                : $"Vorphase zu: {abgegeben} von {gesamt} abgegeben";

            Anzeige.Zeige(sonderregel.Titel, sonderregel.Regeltext, stand, VorphaseLaeuft, sonderregel.Hinweis);
        }

        /// <summary>Haengt die Rueckrufe der Vorphase wieder ab.</summary>
        internal void LoeseVorphase()
        {
            if (BuzzerControlsViewModel == null)
                return;

            BuzzerControlsViewModel.MinigameRoundClosed = null;
            BuzzerControlsViewModel.MinigameSubmitted = null;
            BuzzerControlsViewModel.MinigameReset = null;
        }

        /// <summary>Nach der Vorphase: nur, wen die Regel nennt, darf antworten (M35 C3b) - die anderen Telefone sind gesperrt.</summary>
        internal async Task SetzeAntwortendeAsync()
        {
            if (sonderregel != null && BuzzerControlsViewModel != null)
                await BuzzerControlsViewModel.SetAnswerersAsync(sonderregel.Antwortende, sonderregel.Sperrsaetze);
        }

        /// <summary>
        /// „Runde zuruecksetzen" (V22), erster Teil: die Regel und ihre Listen vergessen die Antworten. Erst danach die Karten -
        /// jede wertet beim Zuruecksetzen die Zelle neu, und das soll ohne Altes geschehen.
        /// </summary>
        internal void VerwirfAntworten()
        {
            (Regel as GleichGedachtAblauf)?.VerwirfAntworten();
            (Regel as TeamAbstimmungAblauf)?.VerwirfStimmen();
            Finale.Leere();
            GleichGedacht.Leere();
            TeamAbstimmung.Leere();
            Anzeige.ZeigeAufloesung([]);
        }

        /// <summary>„Runde zuruecksetzen", zweiter Teil, nach den Karten: der Beamer zeigt wieder den Stand vor der ersten Abgabe.</summary>
        internal void BeginneAntwortenNeu()
        {
            if (Finale.Runde != null)
                Finale.Zeige();
            else if (Team.Regel is { } regel)
                Team.Zeige(regel);

            WerteSonderregel();
            Beratungszeit.NachZuruecksetzen();
        }

        /// <summary>
        /// Was auf den Karten wirkt: eine Teamregel und danach der Joker auf den eigenen Anteil (M37 T5); sonst die Sonderregel
        /// nach ihrer Vorphase, sonst die Joker nach ihrer Runde.
        /// </summary>
        private Func<IReadOnlyDictionary<Guid, SonderregelEingang>, IReadOnlyDictionary<Guid, Punktevorschlag>>? ZellenWertung()
            => Team.Regel is { VorphaseZu: true } team ? e => team.WerteMitJoker(e, Joker.Wirksam is { } offen ? offen.Werte : null)
                : sonderregel is { VorphaseZu: true } regel ? regel.WerteAlle
                : Joker.Wirksam is { } ablauf ? ablauf.WerteAlle
                : null;

        internal void Raeume()
        {
            if (VorphaseLaeuft)
                LoeseVorphase();

            // Die Sperre gilt nur dieser Frage - das Zuruecksetzen danach schickt es an die Telefone.
            if (sonderregel != null)
                BuzzerControlsViewModel?.ClearAnswerers();

            VorphaseLaeuft = false;
            Anzeige.Leere();
            Finale.Leere();
            GleichGedacht.Leere();
            TeamAbstimmung.Leere();
            KandidatenGeaendert();
        }
    }
}
