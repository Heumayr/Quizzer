using LocalBuzzer.Service.Base.States.Minispiele;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Questions.Minispiele;

namespace Quizzer.LogicUnitTests.LocalBuzzer.Base
{
    /// <summary>Montagsmaler am Server (M53): nur der Maler malt und kennt den Begriff, das Bild geht an kein fremdes Telefon.</summary>
    [TestClass]
    public class MontagsmalerStateUnitTests
    {
        private static Partypruefstand Neu() => new(MinigameKind.Drawing, 2, ["Leuchtturm", "Regenbogen"]);

        private static object Strich(int nummer, params int[] punkte) => new { stroke = nummer, color = 1, width = 0, points = punkte };

        private static DrawingClientInfo Info(Partypruefstand p, int spieler) => p.Info<DrawingClientInfo>(p.Spieler[spieler]);

        [TestMethod]
        public void OnlyTheDrawerDrawsAndNobodyElseSeesTermOrPicture()
        {
            var p = Neu();
            p.Starte();

            Assert.IsInstanceOfType<MalerZug>(p.Gib(p.Anna, Strich(1, 10, 20, 30, 40)).Value);
            Assert.IsFalse(p.Gib(p.Bert, Strich(1, 10, 20)).Accepted, "Ein Ratender malt.");
            Assert.AreEqual("Leuchtturm", Info(p, 0).Round.Term);
            Assert.AreEqual(1, Info(p, 0).StrokeCount);

            foreach (var anderer in p.Spieler.Skip(1).Append(null))
            {
                Assert.IsFalse(p.Alles(anderer).Contains("Leuchtturm"), "Der Begriff steht im Zustand eines Ratenden.");
                Assert.AreEqual(0, p.Info<DrawingClientInfo>(anderer).StrokeCount, "Ein Ratender erfaehrt etwas ueber das Bild.");
            }

            Assert.IsFalse(p.Gib(p.Anna, new { guess = "Leuchtturm" }).Accepted, "Der Maler raet seinen eigenen Begriff.");
            Assert.IsFalse(p.Gib(p.Bert, new { guess = "Turm" }).Closed != null);

            var treffer = p.Gib(p.Bert, new { guess = "leuchtturm" });
            Assert.AreEqual(new ErklaerbaerVersuch(true, p.Anna.Id), treffer.Closed!.Submissions[p.Bert.Id]);
            Assert.AreEqual("Leuchtturm", Info(p, 2).Round.Solution);
            Assert.IsFalse(p.Gib(p.Anna, Strich(2, 1, 1)).Accepted, "Nach der Runde wird noch gemalt.");
        }

        [TestMethod]
        public void NothingIsDrawnBeforeTheCountdownEndsOrAfterTheDeadline()
        {
            var p = Neu();
            Assert.IsTrue(p.Spiel.StartNextRound());
            p.Uhr.Vor(Partypruefstand.Vorlauf - TimeSpan.FromMilliseconds(1));
            Assert.IsFalse(p.Gib(p.Anna, Strich(1, 1, 1)).Accepted, "Im Countdown wird gemalt.");

            p.Uhr.Vor(TimeSpan.FromMilliseconds(1));
            Assert.IsTrue(p.Gib(p.Anna, Strich(1, 1, 1)).Accepted);

            p.Uhr.Vor(TimeSpan.FromSeconds(60));
            Assert.IsFalse(p.Gib(p.Anna, Strich(1, 2, 2)).Accepted, "Nach der Frist wird gemalt.");
        }

        [TestMethod]
        public void AReconnectedDrawerGetsThePictureOnceOnRequest()
        {
            var p = Neu();
            p.Starte();
            p.Gib(p.Anna, Strich(1, 10, 20));
            p.Gib(p.Anna, Strich(1, 30, 40));
            Assert.AreEqual(0, Info(p, 0).Strokes.Count, "Das ganze Bild geht mit jedem Stand hinaus.");

            Assert.IsNotInstanceOfType<MalerZug>(p.Gib(p.Anna, new { load = true }).Value, "Das Nachladen waere am Beamer ein Zug.");
            CollectionAssert.AreEqual(new[] { 10, 20, 30, 40 }, Info(p, 0).Strokes.Single().Points.ToList());
            Assert.AreEqual(0, Info(p, 1).Strokes.Count);
            Assert.IsFalse(p.Gib(p.Bert, new { load = true }).Accepted, "Ein Ratender laedt das Bild.");

            p.Gib(p.Anna, Strich(2, 5, 5));
            Assert.AreEqual(0, Info(p, 0).Strokes.Count, "Nach dem Weitermalen geht das ganze Bild wieder mit.");
        }

        [TestMethod]
        public void ANewDrawerAndANewRoundStartWithAnEmptySheet()
        {
            var p = Neu();
            p.Starte();
            p.Gib(p.Anna, Strich(1, 10, 20));
            var regeln = (DrawingRules)p.Spiel.Rules!;

            Assert.IsTrue(p.Spiel.SetPair(p.Anna.Id, null));
            Assert.AreEqual(1, regeln.Striche.Count, "Derselbe Maler verliert sein Bild.");

            Assert.IsTrue(p.Spiel.SetPair(p.Bert.Id, null));
            Assert.AreEqual(0, regeln.Striche.Count);
            p.Uhr.Vor(Partypruefstand.Vorlauf);
            Assert.AreEqual("Regenbogen", Info(p, 1).Round.Term, "Den alten Begriff kennt Anna schon.");
            Assert.IsTrue(p.Gib(p.Bert, Strich(1, 3, 3)).Accepted);

            p.Spiel.CloseRound();
            Assert.AreEqual(1, regeln.Striche.Count, "Nach der Runde soll das Bild am Beamer stehen bleiben.");
            p.Starte();
            Assert.AreEqual(0, regeln.Striche.Count);
        }

        [TestMethod]
        public void AFloodOfStrokesIsCutOff()
        {
            var p = Neu();
            p.Starte();
            var angenommen = Enumerable.Range(1, 100).Count(i => p.Gib(p.Anna, Strich(i, 1, 1)).Accepted);
            Assert.AreEqual(30, angenommen);

            p.Uhr.Vor(TimeSpan.FromSeconds(1));
            Assert.IsTrue(p.Gib(p.Anna, Strich(200, 1, 1)).Accepted, "Nach einer Sekunde geht es nicht weiter.");
        }
    }
}
