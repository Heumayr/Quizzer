using LocalBuzzer.Service.Base.States.Minispiele;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Questions.Minispiele;

namespace Quizzer.Views.GameViews.Minispiele
{
    /// <summary>
    /// Farbfolge im Fragefenster (M53): jede angenommene Folge treibt das Rennen am Beamer, die laengste gewinnt die Feldpunkte als
    /// Vorschlag mit Grund (E1). Die Folge selbst zeigt der Beamer nie.
    /// </summary>
    internal sealed class FarbfolgeAblauf : MinispielAblauf
    {
        /// <summary>Der letzte Stand je Spieler - das Rennen.</summary>
        private readonly Dictionary<Guid, FarbfolgeStand> staende = new();

        /// <summary>Die Wertung der gezaehlten Runde; ein Abbruch danach behaelt sie.</summary>
        private FarbfolgeErgebnis? ergebnis;

        public FarbfolgeAblauf(MinispielSteuerung steuerung)
            : base(steuerung, MinigameKind.ColorSequence)
        {
        }

        public override void ZeigeLaeuft()
            => Anzeige.Zeige($"Farbfolge läuft – höchstens {Frage?.DurationSeconds ?? 0} Sekunden, merkt euch die Farben!",
                FarbfolgeTafel.Rennen(staende, Spieler()));

        public override void Abgabe(MinigameSubmission abgabe)
        {
            // Nach dem Schliessen steht das Ergebnis am Beamer - eine spaet verteilte Folge darf es nicht ueberschreiben.
            if (abgabe.Value is not FarbfolgeStand stand || Zustand?.Phase != MinigamePhase.Running)
                return;

            staende[abgabe.Player.Id] = stand;
            ZeigeLaeuft();
        }

        public override void RundeZu(MinigameRoundClosed runde)
        {
            if (!runde.Aborted)
            {
                var endstaende = runde.Submissions
                    .Where(a => a.Value is FarbfolgeStand)
                    .ToDictionary(a => a.Key, a => (FarbfolgeStand)a.Value);

                ergebnis = FarbfolgeEvaluator.Werte(endstaende, Feldpunkte, Konten());
                Karten?.WerteVorschlaege(ergebnis.Vorschlaege, id => FarbfolgeEvaluator.Describe(ergebnis, id));
                Karten?.MerkeMesswerte(Messwerte.Farbfolge(ergebnis));
            }

            if (ergebnis == null)
            {
                Anzeige.Zeige("Minispiel abgebrochen – diese Runde zählt nicht");
                return;
            }

            Anzeige.Zeige(runde.Aborted ? "Minispiel abgebrochen – der Stand" : "Ergebnis – die längste Folge gewinnt",
                FarbfolgeTafel.Ende(ergebnis, Spieler()));
        }

        /// <summary>Eine Runde gibt es nur einmal - Wiederholen vergisst sie wie das Zuruecksetzen.</summary>
        public override void Wiederhole(int runde) => SetzeZurueck();

        /// <summary>Vergisst Rennen und Wertung; war schon gewertet, auch die Vorschlaege.</summary>
        public override void SetzeZurueck()
        {
            staende.Clear();

            if (ergebnis == null)
                return;

            ergebnis = null;
            Karten?.WerteVorschlaege(new Dictionary<Guid, Punktevorschlag>(), _ => string.Empty);
            Karten?.MerkeMesswerte(new Dictionary<Guid, int>());
        }
    }
}
