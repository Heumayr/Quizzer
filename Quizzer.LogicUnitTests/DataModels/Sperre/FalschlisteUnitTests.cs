using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Questions.Sperre;

namespace Quizzer.LogicUnitTests.DataModels.Sperre
{
    /// <summary>
    /// „Bei Stepfragen ist man dann immer für den nächsten Step gesperrt" (Nutzerwort 2026-12-26): Rest des Schritts und der ganze
    /// nächste, danach von selbst wieder frei.
    /// </summary>
    [TestClass]
    public class FalschlisteUnitTests
    {
        private readonly Guid anna = Guid.NewGuid();
        private readonly Guid bert = Guid.NewGuid();
        private readonly Falschliste liste = new();

        private Sperrgrund? GrundIn(int schritt, int letzter = 5)
            => liste.Stand(schritt, letzter).SingleOrDefault(s => s.Schluessel == anna)?.Grund;

        [TestMethod]
        public void AWrongAnswerLocksThisAndTheNextStepAndThenReleases()
        {
            liste.FalschImSchritt(anna, [anna], schritt: 2);

            var verlauf = Enumerable.Range(2, 4).Select(s => GrundIn(s)).ToArray();

            CollectionAssert.AreEqual(new Sperrgrund?[] { Sperrgrund.NaechstenSchritt, Sperrgrund.DiesenSchritt, null, null }, verlauf);
        }

        [TestMethod]
        [DataRow(2, 2)]
        [DataRow(2, 3)]
        public void WithoutAStepThatReleasesTheLockLastsUntilTheEnd(int schritt, int letzter)
        {
            liste.FalschImSchritt(anna, [anna], schritt);

            Assert.AreEqual(Sperrgrund.BisZumEnde, GrundIn(schritt, letzter));
            Assert.AreEqual(Sperrgrund.BisZumEnde, GrundIn(letzter, letzter), "Der letzte Schritt gibt frei, obwohl er selbst ausgesetzt ist.");
        }

        [TestMethod]
        public void ClearingTheCardTakesBackOnlyAnUnsavedLockButRightTakesBackBoth()
        {
            liste.FalschImSchritt(anna, [anna], 1);
            liste.NimmZurueck(anna, auchGebucht: false);
            Assert.IsNull(GrundIn(1), "Die ungespeicherte Bewertung ist zurückgenommen, die Sperre steht noch.");

            liste.FalschImSchritt(anna, [anna], 1);
            liste.Buche(anna);
            liste.NimmZurueck(anna, auchGebucht: false);
            Assert.IsNotNull(GrundIn(1), "Beim Speichern räumt sich die Karte - die Sperre muss das überleben.");

            liste.NimmZurueck(anna, auchGebucht: true);
            Assert.IsNull(GrundIn(1), "„Doch richtig“ lässt die Sperre stehen.");
        }

        [TestMethod]
        public void TheHostReleasesEveryKindOfLock()
        {
            liste.BringeMit([anna]);
            liste.FalschImSchritt(bert, [bert], 1);
            Assert.AreEqual(Sperrgrund.VorigeFrage, GrundIn(4), "Die mitgebrachte Sperre gilt die ganze Frage.");

            liste.GibFrei(anna);
            liste.GibFrei(bert);

            Assert.AreEqual(0, liste.Stand(1, 5).Count);
        }

        [TestMethod]
        public void ALockForTheNextQuestionDoesNotLockThisOne()
        {
            liste.FalschFuerNaechsteFrage(anna, [anna, bert]);
            liste.FalschImSchritt(bert, [bert], 1);

            var stand = liste.Stand(1, 5).Single(s => s.Schluessel == anna);

            Assert.IsFalse(stand.SperrtJetzt);
            CollectionAssert.AreEquivalent(new[] { anna, bert }, liste.FuerNaechsteFrage.ToList());

            liste.GibFrei(anna);
            Assert.AreEqual(0, liste.FuerNaechsteFrage.Count, "Eine Buzzer-Sperre geht nicht in die nächste Frage mit.");
        }

        [TestMethod]
        public void TakingBackTheRatingRestoresWhoSatOutBefore()
        {
            var aussetzer = new Aussetzer();
            aussetzer.Uebernimm([anna]);
            aussetzer.Uebernimm([bert]);

            aussetzer.NimmZurueck();

            CollectionAssert.AreEqual(new[] { anna }, aussetzer.Spieler.ToList());
        }
    }
}
