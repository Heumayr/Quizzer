using LocalBuzzer.Service.Base.States.Minispiele;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Questions.Minispiele;

namespace Quizzer.Views.GameViews.Minispiele
{
    /// <summary>
    /// Hochstapler im Fragefenster (M53): zwei Phasen, am Beamer nur, wer bereit ist bzw. abgestimmt hat. Wer der Hochstapler ist,
    /// steht dort erst nach der Wahl, beim Spielleiter gleich (<see cref="HochstaplerHilfe"/>). Dann die Vorschlaege mit Grund (E1).
    /// </summary>
    internal sealed class HochstaplerAblauf : MinispielAblauf
    {
        private readonly HashSet<Guid> abgegeben = new();
        private HochstaplerErgebnis? ergebnis;

        public HochstaplerAblauf(MinispielSteuerung steuerung)
            : base(steuerung, MinigameKind.Impostor)
        {
        }

        private int Phase => Zustand?.Round ?? 0;

        public override void ZeigeLaeuft()
        {
            Anzeige.Zeige(
                Phase >= 2
                    ? "Hochstapler – Phase 2: Wer kennt den Begriff nicht? Stimmt am Telefon ab!"
                    : "Hochstapler – Phase 1: Sagt reihum ein Wort zum Begriff auf eurem Telefon!",
                Partytafel.Eingang(abgegeben, Phase >= 2 ? "✓ abgestimmt" : "✓ bereit", Spieler()));
            Steuerung.Hochstapler.Geaendert();
        }

        public override void Abgabe(MinigameSubmission abgabe)
        {
            if (abgabe.Value is not PhasenAbgabe eingang || eingang.Phase != Phase || Zustand?.Phase != MinigamePhase.Running)
                return;

            abgegeben.Add(abgabe.Player.Id);
            ZeigeLaeuft();
        }

        public override void RundeZu(MinigameRoundClosed runde)
        {
            abgegeben.Clear();

            if (!runde.Aborted && runde.Round == 1)
            {
                Anzeige.Zeige("Hochstapler – genug geredet: gleich wird abgestimmt");
                return;
            }

            if (!runde.Aborted && Zustand?.Lenke(r => (r as ImpostorRules)?.Auswertung) is { } auswertung)
            {
                ergebnis = HochstaplerEvaluator.Werte(auswertung, Feldpunkte, Konten());
                Karten?.WerteVorschlaege(ergebnis.Vorschlaege, id => HochstaplerEvaluator.Describe(auswertung, id));
            }

            if (ergebnis is not { Runde: { } gespielt } wertung)
            {
                Anzeige.Zeige("Minispiel abgebrochen – es zählt nichts");
                return;
            }

            Anzeige.Zeige($"{Name(gespielt.Hochstapler)} war der Hochstapler – {(gespielt.Entlarvt ? "entlarvt!" : "nicht entlarvt!")} "
                          + $"Der Begriff: „{gespielt.Begriff}“",
                Partytafel.Punkte(wertung.Vorschlaege, Spieler(), id => HochstaplerEvaluator.Describe(gespielt, id), ende: true),
                HochstaplerEvaluator.Aufloesung(gespielt, Name));
        }

        /// <summary>Eine Phase neu - die Abgaben und eine schon gezaehlte Wahl gelten nicht mehr.</summary>
        public override void Wiederhole(int runde) => SetzeZurueck();

        public override void SetzeZurueck()
        {
            abgegeben.Clear();
            Steuerung.Hochstapler.Geaendert();

            if (ergebnis == null)
                return;

            ergebnis = null;
            Karten?.WerteVorschlaege(new Dictionary<Guid, Punktevorschlag>(), _ => string.Empty);
        }
    }
}
