using LocalBuzzer.Service.Base.States.Minispiele;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions.Minispiele;
using Quizzer.DataModels.Questions.Teams;
using Quizzer.Views.GameViews.Sub;

namespace Quizzer.Views.GameViews.Minispiele
{
    /// <summary>
    /// Eine Minispiel-Art im Fragefenster (M35 C2): wertet die geschlossenen Runden, bringt die Tafel an
    /// den Beamer und vergisst beim Wiederholen. Das Fenster verteilt nur hierher, statt je Art zu
    /// verzweigen; eine neue Art bringt eine Klasse und eine Zeile in <see cref="Fuer"/>.
    /// <para>Je Frage eine Instanz - ihr Zustand gehoert genau dieser Frage.</para>
    /// </summary>
    internal abstract class MinispielAblauf
    {
        protected MinispielAblauf(MinispielSteuerung steuerung, MinigameKind? art)
        {
            Steuerung = steuerung;
            Art = art;
        }

        /// <summary>Die Art, fuer die diese Instanz gebaut ist - wechselt die Frage, gilt sie nicht mehr.</summary>
        public MinigameKind? Art { get; }

        protected MinispielSteuerung Steuerung { get; }

        protected ReaktionAnzeige Anzeige => Steuerung.Reaktion;

        protected MinigameQuestion? Frage => Steuerung.Minispiel;

        protected PlayersResultViewModel? Karten => Steuerung.PlayersResultViewModel;

        protected MinigameState? Zustand => Steuerung.BuzzerControlsViewModel?.MinigameState;

        protected List<(Guid Id, string Name)> Spieler() => Steuerung.MinispielSpieler();

        /// <summary>Der Anzeigename zu einer Id - fuer Gruende und Tafel.</summary>
        protected string Name(Guid id) => Spieler().FirstOrDefault(s => s.Id == id).Name ?? "?";

        /// <summary>Ob das Spiel ein Teamspiel ist (M37 T8) - Ziele nur Gegner, das Glücksrad ohne Robin Hood.</summary>
        protected bool Teamspiel => Steuerung.Coordinate?.Game?.IsTeamGame == true;

        /// <summary>Ob zwei Spieler im selben Team spielen - wie die Aufstellung am Hub; ohne Teamspiel nie.</summary>
        protected bool Teamkollegen(Guid a, Guid b) => Steuerung.Coordinate?.Game is { } spiel && Teamzuordnung.Teamkollegen(spiel, a, b);

        /// <summary>Was „richtig" in diesem Feld bringt - Topf und Grundlage des Anteils (M35 C2).</summary>
        protected int Feldpunkte => Steuerung.Feldpunkte;

        /// <summary>Kontostaende von den Karten und die Einstellung des Spiels - fuer die Kappung (E2).</summary>
        protected Kontostaende Konten()
            => new((Karten?.PlayerResultContextList ?? []).ToDictionary(k => k.Player.Id, k => k.Kontostand),
                Steuerung.Coordinate?.Game?.AllowNegativeScore ?? true);

        /// <summary>Das Paar der Spielerwahl, wie es der Server fuehrt; <c>null</c>, solange keiner gewaehlt ist.</summary>
        protected (Guid A, Guid B)? Paar
            => Zustand?.Rules is IMinigamePairRules { ChooserId: { } a, PartnerId: { } b } ? (a, b) : null;

        /// <summary>Die Strategie zur Art; eine unbekannte spielt wie die Reaktion (Bestand vor C2).</summary>
        public static MinispielAblauf Fuer(MinigameKind? art, MinispielSteuerung steuerung) => art switch
        {
            MinigameKind.TapSprint => new TippsprintAblauf(steuerung),
            MinigameKind.Stopwatch => new StoppuhrAblauf(steuerung),
            MinigameKind.Duel => new DuellAblauf(steuerung),
            MinigameKind.RobberAndGuard => new RaeuberAblauf(steuerung),
            MinigameKind.ShareOrTake => new TeilenAblauf(steuerung),
            MinigameKind.Crash => new ZockerAblauf(steuerung),
            MinigameKind.WheelOfFortune => new GluecksradAblauf(steuerung),
            MinigameKind.MentalArithmetic => new KopfrechnenAblauf(steuerung),
            MinigameKind.Memory => new MemoryAblauf(steuerung),
            MinigameKind.LightningRound => new BlitzrundeAblauf(steuerung),
            MinigameKind.WordScramble => new BuchstabensalatAblauf(steuerung),
            MinigameKind.ExplainIt => new ErklaerbaerAblauf(steuerung),
            MinigameKind.TugOfWar => new TauziehenAblauf(steuerung),
            MinigameKind.ProxyDuel => new StellvertreterAblauf(steuerung),
            MinigameKind.Relay => new StaffelAblauf(steuerung),
            MinigameKind.Bluff => new BluffAblauf(steuerung),
            MinigameKind.HotPotato => new KartoffelAblauf(steuerung),
            MinigameKind.Drawing => new MontagsmalerAblauf(steuerung),
            MinigameKind.Impostor => new HochstaplerAblauf(steuerung),
            MinigameKind.WhoAmongUs => new WerVonUnsAblauf(steuerung),
            MinigameKind.HigherLower => new HoeherTieferAblauf(steuerung),
            MinigameKind.ColorSequence => new FarbfolgeAblauf(steuerung),
            _ => new ReaktionAblauf(steuerung, art),
        };

        /// <summary>Was waehrend der Runde am Beamer steht.</summary>
        public abstract void ZeigeLaeuft();

        /// <summary>Der Countdown einer Art, die ihren Inhalt zurueckhaelt, ist um (M48) - wer ihn am Beamer zeigt, tut es jetzt.</summary>
        public virtual void Beginnt()
        {
        }

        /// <summary>Eine Abgabe ist angenommen - die meisten Arten warten auf das Ende der Runde.</summary>
        public virtual void Abgabe(MinigameSubmission abgabe)
        {
        }

        /// <summary>Eine Runde ist zu oder abgebrochen: werten, Tafel an den Beamer.</summary>
        public abstract void RundeZu(MinigameRoundClosed runde);

        /// <summary>Der Spielleiter spielt die Runde neu (E1) - ihre Wertung zaehlt nicht mehr.</summary>
        public abstract void Wiederhole(int runde);

        /// <summary>„Runde zuruecksetzen" hat das Minispiel am Server auf Anfang gestellt - hier ebenso.</summary>
        public abstract void SetzeZurueck();

        /// <summary>Der Ton zum Ende einer Runde (V5) - der Zocker hat seinen eigenen fuer den Absturz (M35 C4).</summary>
        public virtual void TonZu(MinigameRoundClosed runde) => Klang.Ende();

        /// <summary>Die Frage ist zu oder eine andere kommt - eine laufende Anzeige (Takt) haelt hier an.</summary>
        public virtual void Beende()
        {
        }
    }
}
