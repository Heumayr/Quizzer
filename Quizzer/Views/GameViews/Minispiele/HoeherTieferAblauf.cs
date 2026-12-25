using LocalBuzzer.Service.Base.States.Minispiele;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Questions.Minispiele;

namespace Quizzer.Views.GameViews.Minispiele
{
    /// <summary>
    /// „Höher oder tiefer“ im Fragefenster (M53): der offene Wert und die Frage nach dem naechsten am Beamer, dazu wer noch dabei
    /// ist. Den naechsten Wert zeigt er erst nach der Runde. Was gespielt ist, fuehrt der Server; daraus kommen die Vorschlaege (E1).
    /// </summary>
    internal sealed class HoeherTieferAblauf : MinispielAblauf
    {
        private readonly HashSet<Guid> gewaehlt = new();
        private HoeherTieferErgebnis? ergebnis;

        public HoeherTieferAblauf(MinispielSteuerung steuerung)
            : base(steuerung, MinigameKind.HigherLower)
        {
        }

        private IReadOnlyList<IReadOnlyDictionary<Guid, bool>> Gespielt => Zustand?.Lenke(r => (r as HigherLowerRules)?.Runden) ?? [];

        private (VergleichsWert Bisher, VergleichsWert Naechster)? Paarung
            => Zustand?.Lenke<(VergleichsWert, VergleichsWert)?>(
                r => r is HigherLowerRules { Bisher: { } bisher, Naechster: { } naechster } ? (bisher, naechster) : null);

        public override void ZeigeLaeuft()
        {
            var runde = $"Runde {Zustand?.Round ?? 0} von {Zustand?.Setup.TotalRounds ?? 0}";

            // Bis zum Ende des Countdowns steht der Wert noch auf keinem Telefon - dann auch nicht am Beamer.
            var kopf = Zustand?.WithholdsStart == true || Paarung is not { } paar ? $"{runde} – gleich geht es los"
                : $"{runde} – {paar.Bisher.Name}: {paar.Bisher.Anzeige}. Ist {paar.Naechster.Name} höher oder tiefer?";

            Anzeige.Zeige(kopf, HoeherTieferTafel.Laeuft(Gespielt, gewaehlt, Spieler()));
        }

        public override void Beginnt() => ZeigeLaeuft();

        public override void Abgabe(MinigameSubmission abgabe)
        {
            if (abgabe.Value is not HoeherTieferAbgabe || Zustand?.Phase != MinigamePhase.Running)
                return;

            gewaehlt.Add(abgabe.Player.Id);
            ZeigeLaeuft();
        }

        public override void RundeZu(MinigameRoundClosed runde)
        {
            gewaehlt.Clear();
            Werte();

            if (ergebnis == null)
            {
                Anzeige.Zeige("Minispiel abgebrochen – es zählt nichts");
                return;
            }

            Anzeige.Zeige(
                runde.Aborted || Paarung is not { } paar ? "Minispiel abgebrochen – der Stand"
                    : HoeherTieferEvaluator.Aufloesung(paar.Bisher, paar.Naechster),
                HoeherTieferTafel.Stand(ergebnis, Spieler(), runde.Finished || runde.Aborted));
        }

        /// <summary>Die Runde am Server ist schon neu gestartet und zaehlt dort nicht mehr mit.</summary>
        public override void Wiederhole(int runde) => SetzeZurueck();

        public override void SetzeZurueck()
        {
            gewaehlt.Clear();
            Werte();
        }

        private void Werte()
        {
            var runden = Gespielt;

            if (runden.Count == 0 && ergebnis == null)
                return;

            var wertung = HoeherTieferEvaluator.Werte(runden, Spieler().Select(s => s.Id), Feldpunkte, Konten());
            ergebnis = runden.Count > 0 ? wertung : null;
            Karten?.WerteVorschlaege(wertung.Vorschlaege, id => ergebnis == null ? string.Empty : HoeherTieferEvaluator.Describe(wertung, id));
        }
    }
}
