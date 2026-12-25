using LocalBuzzer.Service.Base.States.Minispiele;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Questions.Minispiele;
using Quizzer.Views.GameViews.Sub;

namespace Quizzer.Views.GameViews.Minispiele
{
    /// <summary>
    /// Montagsmaler im Fragefenster (M53): Runden, Wertung und „Verraten“ wie beim Erklaerbaer. Dazu das Bild - jeder Zug vom
    /// Telefon des Malers steht sofort am Beamer, und nach der Runde bleibt es neben der Aufloesung stehen.
    /// </summary>
    internal sealed class MontagsmalerAblauf : ErklaerbaerAblauf
    {
        private MalerBlatt blatt = new();

        public MontagsmalerAblauf(MinispielSteuerung steuerung)
            : base(steuerung, MinigameKind.Drawing, BegriffsspielWorte.Montagsmaler)
        {
        }

        public override string? Begriff => (Zustand?.Rules as DrawingRules)?.CurrentTerm;

        /// <summary>
        /// Start, Wiederholung oder ein anderer Maler. Das Bild kommt vom Server: legt der Spielleiter denselben Maler noch einmal
        /// fest, malt der dort weiter.
        /// </summary>
        public override void ZeigeLaeuft()
        {
            blatt = new(Zustand?.Lenke(r => (r as DrawingRules)?.Striche));
            Anzeige.Zeige(KopfLaeuft);
            Anzeige.ZeigeZeichnung(blatt);
            Steuerung.Erklaerbaer.Geaendert();
        }

        public override void Abgabe(MinigameSubmission abgabe)
        {
            if (abgabe.Value is MalerZug zug && Zustand?.Phase == MinigamePhase.Running)
                blatt.Wende(zug);
        }

        protected override void Zeige(bool abgebrochen, int? runde, bool ende)
        {
            base.Zeige(abgebrochen, runde, ende);

            if (!abgebrochen)
                Anzeige.ZeigeZeichnung(blatt);
        }
    }
}
