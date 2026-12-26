using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using Quizzer.Views.GameViews.Fragefenster;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>Die Aufdeckfrage in der Hand der Spielleitung (M78): Regler, Klick ins Bild, Automatik und Buzzer.</summary>
    [TestClass]
    public class AufdecksteuerungUnitTests
    {
        /// <summary>Das Fragefenster ohne Fenster: blättert wie das echte und meldet den Schrittwechsel.</summary>
        private sealed class Fenster : IAufdeckFenster
        {
            private readonly RevealQuestion frage;
            private int stelle;

            internal Fenster(RevealMode modus, RevealOptions? optionen = null, int schritte = 4)
            {
                frage = new RevealQuestion { Id = Guid.NewGuid(), Mode = modus, OptionsJson = RevealOptions.ToJson(optionen ?? new()) };

                // Zwei Flächen je Schritt nebeneinander, je Schritt eine Zeile.
                frage.AreasJson = RevealAreas.ToJson(Enumerable.Range(0, 2 * schritte)
                    .Select(i => new RevealArea(i % 2 * 0.5, i / 2 / (double)schritte, 0.5, 1.0 / schritte, null, i / 2)));

                for (var i = 0; i < schritte; i++)
                    frage.Steps.Add(new QuestionStepResource { Id = Guid.NewGuid(), SequenceNumber = (i + 1) * 10, Designation = $"Aufdecken {i + 1}" });

                frage.CalculateOrderdSteps();
                Steuerung = new Aufdecksteuerung(this);
            }

            internal Aufdecksteuerung Steuerung { get; }

            internal bool Verweigert { get; set; }

            internal int Rufe { get; private set; }

            public QuestionBase? Question => frage;

            public QuestionStepResource? CurrentStep => frage.OrderedSteps[stelle];

            public QuestionStepResource? NextStep => stelle + 1 < frage.OrderedSteps.Length ? frage.OrderedSteps[stelle + 1] : null;

            public bool IsDone { get; set; }

            public bool VorphaseLaeuft { get; set; }

            public void Weiter()
            {
                Rufe++;

                if (!Verweigert)
                    Gehe(stelle + 1);
            }

            internal void Gehe(int ziel)
            {
                var vorher = CurrentStep;
                stelle = ziel;
                Steuerung.SchrittGewechselt(vorher);
            }

            /// <summary>Aufdeckschritt n, ab 1. Davor stehen Start- und Fragebildschirm.</summary>
            internal Fenster AufSchritt(int n)
            {
                while (Aufdeckschritt < n)
                    Gehe(stelle + 1);

                return this;
            }

            internal int Aufdeckschritt => frage.OrderedSteps.Take(stelle + 1).Count(s => !s.IsStart && !s.IsQuestionOnly && !s.IsFinish);

            internal bool AmAbschluss => CurrentStep!.IsFinish;

            internal Quizzer.Views.GameViews.QuestionViews.Typed.Aufdeckzustand Zustand => Steuerung.ZustandFuer(CurrentStep, Aufdeckschritt, 4);
        }

        private static void Laufe(Fenster f, double sekunden)
        {
            // Der erste Takt nach dem Start misst gegen die echte Uhr, deshalb von „jetzt" aus vorwärts.
            var jetzt = DateTime.UtcNow;

            for (var t = 0.0; t <= sekunden; t += 0.5)
                f.Steuerung.Takt(jetzt.AddSeconds(t));
        }

        [TestMethod]
        public void TheSliderChangesOnlyTheCurrentStep()
        {
            var f = new Fenster(RevealMode.Blur).AufSchritt(2);
            Assert.AreEqual(50, f.Steuerung.Verschleierung);

            f.Steuerung.Verschleierung = 80;
            Assert.AreEqual(0.8, f.Zustand.Anteil, 1e-9);
            Assert.AreEqual(0.25, f.Steuerung.ZustandFuer(f.NextStep, 3, 4).Anteil, 1e-9, "„Als Nächstes“ zeigt, was wirklich kommt.");

            f.AufSchritt(3);
            Assert.AreEqual(0.25, f.Zustand.Anteil, 1e-9, "Der nächste Schritt gilt wieder wie eingerichtet.");
        }

        [TestMethod]
        public void AClickUncoversOneAreaAndASecondCoversItAgain()
        {
            var f = new Fenster(RevealMode.Areas).AufSchritt(1);
            Assert.AreEqual(6, f.Zustand.Verdeckt.Count);

            f.Steuerung.KlickAuf(0.75, 0.9);
            Assert.AreEqual(5, f.Zustand.Verdeckt.Count);
            Assert.IsFalse(f.Zustand.Verdeckt.Any(v => v.Nummer == 7));

            f.AufSchritt(2);
            Assert.IsFalse(f.Zustand.Verdeckt.Any(v => v.Nummer == 7), "Einmal aufgedeckt bleibt aufgedeckt.");

            f.Steuerung.KlickAuf(0.75, 0.9);
            Assert.IsTrue(f.Zustand.Verdeckt.Any(v => v.Nummer == 7));

            f.Steuerung.KlickAuf(0.1, 0.1);
            Assert.AreEqual(4, f.Zustand.Verdeckt.Count, "Was der Schritt schon freigab, deckt ein Klick nicht wieder zu.");
        }

        [TestMethod]
        public void AClickMovesTheLight()
        {
            var f = new Fenster(RevealMode.Spotlight).AufSchritt(1);
            f.Steuerung.KlickAuf(0.2, 0.7);

            Assert.AreEqual((0.2, 0.7), (f.Zustand.FokusX, f.Zustand.FokusY));

            f.Steuerung.WieImSchrittCommand.Execute(null);
            Assert.AreEqual((0.5, 0.5), (f.Zustand.FokusX, f.Zustand.FokusY));
        }

        [TestMethod]
        public void NothingWorksBeforeThePictureIsShown()
        {
            var f = new Fenster(RevealMode.Areas);

            f.Steuerung.KlickAuf(0.1, 0.1);
            f.Steuerung.Starte();
            Assert.IsFalse(f.Steuerung.Laeuft, "Auf dem Startbildschirm ist die Frage noch nicht vorgelesen.");

            f.AufSchritt(1);
            Assert.AreEqual(6, f.Zustand.Verdeckt.Count);
        }

        [TestMethod]
        public void TheAutomaticStopsBeforeTheSolution()
        {
            var f = new Fenster(RevealMode.Blur, new() { AutoSeconds = 2 });
            f.Gehe(1);
            f.Steuerung.Starte();
            Assert.AreEqual(1, f.Aufdeckschritt, "Von der Frage aus kommt das Bild sofort.");

            Laufe(f, 30);

            Assert.AreEqual(4, f.Aufdeckschritt);
            Assert.IsFalse(f.AmAbschluss, "Die Auflösung zeigt nur die Spielleitung.");
            Assert.IsFalse(f.Steuerung.Laeuft);
        }

        [TestMethod]
        public void SmoothGoesBetweenTheSteps()
        {
            var f = new Fenster(RevealMode.Pixelate, new() { AutoSeconds = 10, Smooth = true }).AufSchritt(1);
            f.Steuerung.Starte();
            Laufe(f, 5);

            Assert.AreEqual(1, f.Aufdeckschritt);
            Assert.AreEqual(0.625, f.Zustand.Anteil, 0.02);
        }

        [TestMethod]
        public void ItStartsByItselfOnlyWhenTheQuestionSaysSo()
        {
            var mit = new Fenster(RevealMode.Zoom, new() { AutoStart = true });
            mit.Gehe(1);
            Assert.IsFalse(mit.Steuerung.Laeuft, "Die Frage wird noch vorgelesen.");
            mit.Gehe(2);
            Assert.IsTrue(mit.Steuerung.Laeuft);

            Assert.IsFalse(new Fenster(RevealMode.Zoom).AufSchritt(1).Steuerung.Laeuft);
        }

        [TestMethod]
        public void ABuzzStopsAndHidesAndANewRoundContinues()
        {
            var f = new Fenster(RevealMode.Blur, new() { HideOnBuzz = true }).AufSchritt(1);
            f.Steuerung.Starte();

            f.Steuerung.Gebuzzert();
            Assert.IsFalse(f.Steuerung.Laeuft);
            Assert.IsTrue(f.Zustand.Ausgeblendet);

            f.Steuerung.NeueRunde();
            Assert.IsTrue(f.Steuerung.Laeuft);
            Assert.IsFalse(f.Zustand.Ausgeblendet);
        }

        /// <summary>Wer von Hand angehalten hat, will nicht, dass eine neue Runde weiterläuft.</summary>
        [TestMethod]
        public void ANewRoundStartsNothingThatWasStoppedByHand()
        {
            var f = new Fenster(RevealMode.Blur).AufSchritt(1);
            f.Steuerung.Starte();
            f.Steuerung.AutomatikCommand.Execute(null);
            f.Steuerung.NeueRunde();

            Assert.IsFalse(f.Steuerung.Laeuft);
        }

        /// <summary>Lehnt jemand die Rückfrage vor einem Schritt ab, kommt sie nicht mit jedem Takt wieder.</summary>
        [TestMethod]
        public void ARefusedStepStopsTheAutomatic()
        {
            var f = new Fenster(RevealMode.Blur, new() { AutoSeconds = 1 }).AufSchritt(1);
            f.Steuerung.Starte();
            f.Verweigert = true;
            Laufe(f, 5);

            Assert.AreEqual(1, f.Rufe);
            Assert.IsFalse(f.Steuerung.Laeuft);
        }

        [TestMethod]
        public void TheSolutionIsNeverHiddenOrTinted()
        {
            var f = new Fenster(RevealMode.Areas, new() { Tint = RevealTint.Gray, Remainder = 0.5 }).AufSchritt(4);
            f.Steuerung.AusblendenCommand.Execute(null);
            Assert.IsTrue(f.Zustand.Ausgeblendet);

            f.Gehe(6);
            Assert.IsTrue(f.AmAbschluss);
            Assert.IsTrue(f.Zustand.Aufgeloest);
            Assert.IsFalse(f.Zustand.Ausgeblendet);
            Assert.AreEqual(0, f.Zustand.Verdeckt.Count);
        }
    }
}
