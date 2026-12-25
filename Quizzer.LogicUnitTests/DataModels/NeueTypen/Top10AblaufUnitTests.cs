using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Top10;

namespace Quizzer.LogicUnitTests.DataModels.NeueTypen
{
    /// <summary>Der Ablauf von „Top 10" (M54): Reihenfolge, Ausscheiden, Ende und Rücknahme.</summary>
    [TestClass]
    public class Top10AblaufUnitTests
    {
        private static readonly Guid A = Guid.NewGuid();
        private static readonly Guid B = Guid.NewGuid();
        private static readonly Guid C = Guid.NewGuid();

        private static Top10Ablauf Neu(params Guid[] spieler) => new(Begriffsliste.Lies("Berlin\nHamburg\nMünchen\nKöln"), spieler);

        [TestMethod]
        public void AHitUncoversThePlaceAndPassesTheTurn()
        {
            var ablauf = Neu(A, B, C);

            Assert.AreEqual(Top10Urteil.Treffer, ablauf.Nenne("Muenchen"));
            Assert.AreEqual(B, ablauf.AnDerReihe);
            Assert.AreEqual(new Top10Platz(3, "München", true, A), ablauf.Plaetze[2]);
            Assert.AreEqual(1, ablauf.Plaetze.Count(p => p.Offen));
        }

        [TestMethod]
        public void AMissDropsThePlayerAndTheNextOneFollows()
        {
            var ablauf = Neu(A, B, C);

            Assert.AreEqual(Top10Urteil.Daneben, ablauf.Nenne("Wien"));
            Assert.AreEqual(B, ablauf.AnDerReihe);
            ablauf.Nenne("Berlin");
            Assert.AreEqual(C, ablauf.AnDerReihe);
            ablauf.Nenne("Hamburg");
            Assert.AreEqual(B, ablauf.AnDerReihe, "A ist draußen und kommt nicht mehr dran.");
        }

        [TestMethod]
        public void TheLastInTheRowDroppingOutStartsTheRowAgain()
        {
            var ablauf = Neu(A, B, C);
            ablauf.Nenne("Berlin");
            ablauf.Nenne("Hamburg");
            ablauf.ScheideAus();

            Assert.AreEqual(A, ablauf.AnDerReihe);
        }

        [TestMethod]
        public void AnEntryNamedTwiceKeepsTheTurn()
        {
            var ablauf = Neu(A, B);
            ablauf.Nenne("Berlin");

            Assert.AreEqual(Top10Urteil.SchonGenannt, ablauf.Nenne("berlin"));
            Assert.AreEqual(B, ablauf.AnDerReihe);
            CollectionAssert.AreEqual(new[] { A, B }, ablauf.Dabei.ToArray());
        }

        [TestMethod]
        public void TheLastOneLeftWinsOnlyWithAHitOfTheirOwn()
        {
            var ablauf = Neu(A, B);
            ablauf.Nenne("Wien");

            Assert.IsFalse(ablauf.Beendet, "B hat noch nichts genannt - ein Treffer muss es schon sein.");
            Assert.AreEqual(0, ablauf.Sieger.Count);

            ablauf.Nenne("Berlin");
            Assert.IsTrue(ablauf.Beendet);
            CollectionAssert.AreEqual(new[] { B }, ablauf.Sieger.ToArray());
            Assert.IsNull(ablauf.AnDerReihe);
            Assert.IsNull(ablauf.Nenne("Hamburg"), "Nach dem Ende nimmt es nichts mehr an.");
        }

        [TestMethod]
        public void WhenEveryoneMissesNobodyWins()
        {
            var ablauf = Neu(A, B);
            ablauf.Nenne("Wien");
            ablauf.Nenne("Graz");

            Assert.IsTrue(ablauf.Beendet);
            Assert.AreEqual(0, ablauf.Sieger.Count);
        }

        [TestMethod]
        public void AFullListLetsAllRemainingWin()
        {
            var ablauf = Neu(A, B);

            foreach (var stadt in new[] { "Berlin", "Hamburg", "München", "Köln" })
                ablauf.Nenne(stadt);

            CollectionAssert.AreEqual(new[] { A, B }, ablauf.Sieger.ToArray());
        }

        [TestMethod]
        public void TakingBackRestoresTheTurnEvenAfterTheEnd()
        {
            var ablauf = Neu(A, B);
            ablauf.Nenne("Berlin");
            ablauf.Nenne("Wien");
            Assert.IsTrue(ablauf.Beendet);

            Assert.IsTrue(ablauf.NimmZurueck());
            Assert.AreEqual(B, ablauf.AnDerReihe);
            Assert.IsTrue(ablauf.DeckeAuf(2), "Die Spielleitung lässt die Antwort doch gelten.");
            Assert.AreEqual(B, ablauf.Plaetze[1].Von);
            Assert.AreEqual(A, ablauf.AnDerReihe);
            Assert.IsFalse(ablauf.DeckeAuf(2), "Ein offener Platz geht nicht noch einmal auf.");
        }

        [TestMethod]
        public void OnePlayerAlonePlaysUntilTheFirstMiss()
        {
            var ablauf = Neu(A);
            ablauf.Nenne("Berlin");

            Assert.IsFalse(ablauf.Beendet);
            Assert.AreEqual(A, ablauf.AnDerReihe);
        }

        [TestMethod]
        public void TheOneWithTheFewestPointsBegins()
            => CollectionAssert.AreEqual(new[] { B, C, A }, Top10Ablauf.Zugfolge([(A, 300), (B, 100), (C, 100)]).ToArray());
    }
}
