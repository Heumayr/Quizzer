using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Sperre;
using Quizzer.DataModels.Questions.Teams;
using Quizzer.Views.StaticRessources;
using System.Windows;
using System.Windows.Input;
using static Quizzer.Views.GameViews.Sub.PlayerResultContext;

namespace Quizzer.Views.GameViews.Sperre
{
    /// <summary>
    /// Der Spielmodus „Sperre statt Minuspunkte" am Fragefenster: „falsch" auf einer Karte sperrt das Telefon, der Weg durch die
    /// Schritte gibt es wieder frei, und die Spielleitung kann jederzeit selbst freigeben. Wie lange gesperrt ist, rechnet
    /// <see cref="Falschliste"/>; welche Zelle wie sperrt, sagt <see cref="Sperrmodus"/>.
    /// </summary>
    public sealed class Antwortsperre : UcViewModelBase
    {
        private readonly ISperrFenster fenster;
        private Falschliste liste = new();
        private bool laeuft;
        private bool nimmtAuf;
        private int schritt;

        internal Antwortsperre(ISperrFenster fenster) => this.fenster = fenster;

        private Game? Spiel => fenster.Coordinate?.Game;

        private Sperrdauer Dauer => laeuft
            ? Sperrmodus.Dauer(Spiel, fenster.Coordinate, fenster.Question, fenster.AntwortLayout)
            : Sperrdauer.Keine;

        // --- Was die Karten lesen ---

        /// <summary>
        /// Ob eine rundweg falsche Abgabe schon als „falsch" vorgeschlagen wird. Im Spiel mit Minuspunkten nie; an Zellen mit Regel
        /// auch hier nicht, dort wertet die Regel.
        /// </summary>
        internal bool SchlaegtFalschVor
            => Dauer == Sperrdauer.NaechsteFrage && fenster.Coordinate is { SpecialRule: DataModels.Enumerations.CellSpecialRule.None };

        /// <summary>Was „falsch" bewirkt, etwa „sperrt für den nächsten Schritt"; leer, wenn es nicht sperrt.</summary>
        internal string Wirkung => Dauer switch
        {
            Sperrdauer.NaechsterSchritt => schritt + 2 > LetzterSchritt ? "sperrt bis zum Ende der Frage" : "sperrt auch für den nächsten Schritt",
            Sperrdauer.NaechsteFrage => "setzt die nächste Frage aus",
            _ => string.Empty,
        };

        // --- Ablauf der Frage ---

        /// <summary>Beim Öffnen, vor dem Ausspielen: wer wegen der vorigen Frage aussetzt. An einer schon gespielten Zelle geschieht nichts.</summary>
        internal async Task BeginneAsync()
        {
            liste = new Falschliste();
            schritt = 0;
            laeuft = Sperrmodus.Gilt(Spiel) && fenster.Coordinate is { IsDone: false };
            nimmtAuf = laeuft && Sperrmodus.NimmtSperreAuf(Spiel, fenster.Coordinate, fenster.Question);

            if (nimmtAuf)
            {
                var mitspieler = Teamzuordnung.Teilnehmer(Spiel!).Select(x => x.PlayerId).ToHashSet();
                var ausgesetzt = fenster.Aussetzer?.Spieler.Where(mitspieler.Contains).ToList() ?? [];

                // Lagen alle falsch, bliebe niemand übrig, der antwortet - dann spielt jeder mit.
                if (ausgesetzt.Count < mitspieler.Count)
                    liste.BringeMit(ausgesetzt);
            }

            fenster.BuzzerControlsViewModel?.SetzeTeamSperreBeimBuzzern(!Sperrmodus.Gilt(Spiel));
            await UebertrageAsync();
        }

        /// <summary>Eine Karte ist bewertet, anders bewertet oder gebucht.</summary>
        /// <param name="bucht">Die Bewertung wird gerade gespeichert und dabei von der Karte geräumt.</param>
        internal void Bewertet(Guid spieler, ScoreSuggestion bewertung, bool bucht)
        {
            var dauer = Dauer;

            if (dauer == Sperrdauer.Keine)
                return;

            var betroffen = Betroffene(spieler, dauer);
            var schluessel = betroffen.Count > 1 ? Teamzuordnung.TeamVon(Spiel!, spieler) ?? spieler : spieler;

            if (bucht)
                liste.Buche(schluessel);
            else if (bewertung != ScoreSuggestion.Wrong)
                liste.NimmZurueck(schluessel, auchGebucht: bewertung == ScoreSuggestion.Right);
            else if (dauer == Sperrdauer.NaechsteFrage)
                liste.FalschFuerNaechsteFrage(schluessel, betroffen);
            else
                liste.FalschImSchritt(schluessel, betroffen, schritt);

            _ = UebertrageAsync();
        }

        /// <summary>Beim Buzzern und an einer Teamregel antwortet einer für sein Team - dann trifft es das ganze Team.</summary>
        private IReadOnlyList<Guid> Betroffene(Guid spieler, Sperrdauer dauer)
        {
            var fuerTeam = dauer == Sperrdauer.NaechsterSchritt || Sperrmodus.IstTeamregel(fenster.Coordinate!);

            return fuerTeam && Teamzuordnung.TeamVon(Spiel!, spieler) is { } team
                ? Teamzuordnung.Teilnehmer(Spiel!).Select(x => x.PlayerId).Where(id => Teamzuordnung.TeamVon(Spiel!, id) == team).ToList()
                : [spieler];
        }

        /// <summary>
        /// Der Beamer zeigt einen anderen Schritt. Zurückblättern sperrt nicht wieder; Lösung und Abschluss geben nicht frei - dort
        /// gibt es nichts mehr zu raten.
        /// </summary>
        internal void SchrittGewechselt()
        {
            if (!laeuft || fenster.CurrentStep is not { } aktuell || !IstRateschritt(aktuell))
                return;

            var neu = Math.Max(schritt, Array.IndexOf(fenster.QuestionOrderedSteps, aktuell));

            if (neu == schritt)
                return;

            schritt = neu;
            _ = UebertrageAsync();
        }

        private static bool IstRateschritt(QuestionStepResource s) => !s.IsFinish && !s.IsResult;

        private int LetzterSchritt => Array.FindLastIndex(fenster.QuestionOrderedSteps, IstRateschritt);

        /// <summary>Beim Schließen, nach dem Buchen: wer die nächste Frage aussetzt. Nur angesehen heißt nicht gespielt.</summary>
        internal async Task BeendeAsync()
        {
            if (laeuft && fenster.IstGespielt && fenster.Aussetzer is { } aussetzer)
            {
                var warten = nimmtAuf ? [] : aussetzer.Spieler;
                aussetzer.Uebernimm(liste.FuerNaechsteFrage.Concat(warten));
            }

            laeuft = false;
            liste = new Falschliste();
            await UebertrageAsync();
        }

        // --- Anzeige und Freigabe ---

        /// <summary>Je Gesperrtem eine Zeile mit „Freigeben".</summary>
        public IReadOnlyList<Sperrzeile> Zeilen { get; private set; } = [];

        public Visibility Sichtbarkeit => Zeilen.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        public Visibility AlleFreigebenVisibility => Zeilen.Count > 1 ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>„Gesperrt nach falscher Antwort" - und dazu, wenn niemand mehr antworten kann.</summary>
        public string Kopf { get; private set; } = string.Empty;

        public ICommand FreigebenCommand => field ??= new AsyncRelayCommand(p => p is Sperrzeile zeile ? GibFreiAsync([zeile]) : Task.CompletedTask);

        public ICommand AlleFreigebenCommand => field ??= new AsyncRelayCommand(_ => GibFreiAsync(Zeilen));

        private async Task GibFreiAsync(IReadOnlyList<Sperrzeile> zeilen)
        {
            foreach (var zeile in zeilen)
            {
                liste.GibFrei(zeile.Stand.Schluessel);

                // Wer hier frei ist, setzt auch dann nicht aus, wenn diese Frage ungespielt zugeht.
                foreach (var spieler in zeile.Stand.Spieler)
                    fenster.Aussetzer?.GibFrei(spieler);
            }

            await UebertrageAsync();
        }

        /// <summary>Bringt den Stand auf Telefone und Spielleiterfenster.</summary>
        private async Task UebertrageAsync()
        {
            var stand = laeuft ? liste.Stand(schritt, LetzterSchritt) : [];
            var gesperrt = stand.Where(s => s.SperrtJetzt).ToList();
            var saetze = new Dictionary<Guid, string>();

            foreach (var sperre in gesperrt)
                foreach (var spieler in sperre.Spieler)
                    saetze.TryAdd(spieler, sperre.Telefonsatz(team: sperre.Spieler.Count > 1));

            Zeilen = [.. stand.Select(s => new Sperrzeile(s, NameVon(s)))];
            Kopf = KopfFuer(gesperrt.Count, saetze.Count);

            OnPropertyChanged(nameof(Zeilen));
            OnPropertyChanged(nameof(Kopf));
            OnPropertyChanged(nameof(Sichtbarkeit));
            OnPropertyChanged(nameof(AlleFreigebenVisibility));

            try
            {
                if (fenster.BuzzerControlsViewModel is { } buzzer)
                    await buzzer.SetzeAussetzendeAsync(saetze);
            }
            catch (Exception ex)
            {
                ExceptionManager.HandleException(ex);
            }
        }

        private string KopfFuer(int sperren, int spieler)
        {
            if (sperren == 0)
                return "Falsche Antwort";

            return Spiel is { } spiel && spieler >= Teamzuordnung.Teilnehmer(spiel).Count
                ? "Alle sind gesperrt – freigeben oder auflösen"
                : "Gesperrt nach falscher Antwort";
        }

        private string NameVon(Sperrstand stand)
            => Spiel?.GameTeams.FirstOrDefault(t => t.Id == stand.Schluessel)?.Name
               ?? Spiel?.Players.FirstOrDefault(p => p.Id == stand.Schluessel)?.CalculatedDisplayName
               ?? "?";
    }

    /// <summary>Ein Gesperrter im Fragefenster.</summary>
    public sealed record Sperrzeile(Sperrstand Stand, string Name)
    {
        public string Text => $"{Name} – {Stand.Dauertext}";
    }
}
