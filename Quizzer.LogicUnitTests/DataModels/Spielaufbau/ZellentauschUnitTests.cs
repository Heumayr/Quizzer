using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions.Spielaufbau;

namespace Quizzer.LogicUnitTests.DataModels.Spielaufbau
{
    /// <summary>Fragen im Spielfeld verschieben, tauschen, leeren - und was dabei mitwandert.</summary>
    [TestClass]
    public class ZellentauschUnitTests
    {
        private readonly Game spiel = new() { Id = Guid.NewGuid() };

        private GameGridCoordinate Zelle(int punkte = 0, CellSpecialRule regel = CellSpecialRule.None)
        {
            var zelle = new GameGridCoordinate { Id = Guid.NewGuid(), Game = spiel, GameId = spiel.Id };

            if (punkte > 0)
            {
                zelle.QuestionBase = new DefaultQuestion { Id = Guid.NewGuid(), Points = punkte, Difficulty = default };
                zelle.QuestionBaseId = zelle.QuestionBase.Id;
                zelle.SpecialRule = regel;
                zelle.SpecialRuleAnnounced = regel != CellSpecialRule.None;
            }

            zelle.CalculateAndSetCurrentPoints();
            return zelle;
        }

        private static CellSpecialRule EineRegel => Enum.GetValues<CellSpecialRule>().First(r => r != CellSpecialRule.None);

        [TestMethod]
        public void MovingToAnEmptyCellTakesQuestionRuleAndPointsAlong()
        {
            var (von, nach) = (Zelle(300, EineRegel), Zelle());
            var frage = von.QuestionBaseId;

            Assert.IsTrue(Zellentausch.Move(von, nach));

            Assert.AreEqual(frage, nach.QuestionBaseId);
            Assert.AreEqual(300, nach.CurrentPoints);
            Assert.AreEqual(EineRegel, nach.SpecialRule);
            Assert.IsTrue(nach.SpecialRuleAnnounced);
            Assert.IsFalse(von.HatFrage);
            Assert.AreEqual(0, von.CurrentPoints);
            Assert.AreEqual(CellSpecialRule.None, von.SpecialRule, "Auf der leeren Zelle blieb die Sonderregel liegen.");
        }

        [TestMethod]
        public void MovingOntoAQuestionSwapsBoth()
        {
            var (a, b) = (Zelle(100), Zelle(500, EineRegel));

            Assert.IsTrue(Zellentausch.Move(a, b));

            Assert.AreEqual((500, 100), (a.CurrentPoints, b.CurrentPoints));
            Assert.AreEqual((EineRegel, CellSpecialRule.None), (a.SpecialRule, b.SpecialRule));
        }

        [TestMethod]
        [DataRow(true, false)]
        [DataRow(false, true)]
        public void APlayedCellNeitherGivesNorTakes(bool ersteGespielt, bool nurErgebnis)
        {
            var (a, b) = (Zelle(100), Zelle(500));
            var gespielt = ersteGespielt ? a : b;

            if (nurErgebnis)
                gespielt.QuestionResults.Add(new QuestionResult());
            else
                gespielt.IsDone = true;

            Assert.IsFalse(Zellentausch.Move(a, b));
            Assert.IsFalse(Zellentausch.Clear(gespielt));
            Assert.AreEqual((100, 500), (a.QuestionBase!.Points, b.QuestionBase!.Points));
        }

        [TestMethod]
        public void NothingHappensWithoutAQuestionOrOnTheSameCell()
        {
            var (leer, voll) = (Zelle(), Zelle(100));

            Assert.IsFalse(Zellentausch.Move(leer, voll));
            Assert.IsFalse(Zellentausch.Move(voll, voll));
            Assert.IsFalse(Zellentausch.Clear(leer));
            Assert.IsTrue(voll.HatFrage);
        }

        [TestMethod]
        public void ClearingRemovesQuestionRuleAndPoints()
        {
            var zelle = Zelle(300, EineRegel);

            Assert.IsTrue(Zellentausch.Clear(zelle));

            Assert.IsNull(zelle.QuestionBaseId);
            Assert.AreEqual((0, CellSpecialRule.None, false), (zelle.CurrentPoints, zelle.SpecialRule, zelle.SpecialRuleAnnounced));
        }
    }
}
