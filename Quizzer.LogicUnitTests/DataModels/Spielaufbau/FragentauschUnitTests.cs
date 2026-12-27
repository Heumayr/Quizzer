using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Helpers;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Spielaufbau;

namespace Quizzer.LogicUnitTests.DataModels.Spielaufbau
{
    /// <summary>M82: wer eine Frage schon kennt, und was an ihre Stelle kommt.</summary>
    [TestClass]
    public class FragentauschUnitTests
    {
        private static readonly Guid Erdkunde = Guid.NewGuid();
        private static readonly Guid Musik = Guid.NewGuid();

        private readonly Guid anna = Guid.NewGuid();
        private readonly Guid ben = Guid.NewGuid();
        private readonly Game spiel = new() { Id = Guid.NewGuid() };

        private static QuestionBase Frage(int punkte, Guid? kategorie = null, QuestionType typ = QuestionType.Default)
        {
            var frage = Factory.CreateNewQuestion(typ);
            (frage.Id, frage.Points, frage.CategoryId, frage.Designation) = (Guid.NewGuid(), punkte, kategorie ?? Erdkunde, $"Frage {punkte}");
            return frage;
        }

        private GameGridCoordinate Zelle(QuestionBase frage, int x = 0, bool gespielt = false, CellSpecialRule regel = CellSpecialRule.None)
        {
            var zelle = new GameGridCoordinate
            {
                Id = Guid.NewGuid(), Game = spiel, GameId = spiel.Id, X = x, Y = spiel.GameGridCoordinates.Count,
                QuestionBase = frage, QuestionBaseId = frage.Id, IsDone = gespielt, SpecialRule = regel,
            };
            spiel.GameGridCoordinates.Add(zelle);
            return zelle;
        }

        private static Fragenkenntnis Kennt(params (QuestionBase Frage, Guid[] Spieler)[] was)
            => new(was.ToDictionary(w => w.Frage.Id, w => (IReadOnlySet<Guid>)w.Spieler.ToHashSet()));

        private QuestionBase? Ersatz(GameGridCoordinate zelle, params QuestionBase[] fragen)
            => Fragentausch.Vorschlag(spiel, [zelle], fragen, _ => true).SingleOrDefault()?.Frage;

        [TestMethod]
        public void OnlyWhoSitsAtTheTableCounts()
        {
            var (a, b, c) = (Frage(100), Frage(200), Frage(300));
            var (spaet, frueh) = (Zelle(a, x: 1), Zelle(b));
            Zelle(c);
            var kenntnis = Kennt((a, [anna, ben]), (b, [ben]), (c, [Guid.NewGuid()]));

            var bekannt = kenntnis.InSpiel(spiel, [anna, ben]);

            CollectionAssert.AreEqual(new[] { frueh, spaet }, bekannt.Select(x => x.Zelle).ToArray());
            CollectionAssert.AreEquivalent(new[] { anna, ben }, bekannt[1].Kenner.ToArray());
            CollectionAssert.AreEqual(new[] { spaet }, kenntnis.InSpiel(spiel, [anna]).Select(x => x.Zelle).ToArray());
        }

        [TestMethod]
        public void PlayedCellsAndMinigamesAreNoAdvantage()
        {
            var (gespielt, minispiel) = (Frage(100), Frage(100, typ: QuestionType.Minigame));
            Zelle(gespielt, gespielt: true);
            Zelle(minispiel);
            var kenntnis = Kennt((gespielt, [anna]), (minispiel, [anna]));

            Assert.AreEqual(0, kenntnis.InSpiel(spiel, [anna]).Count);

            // „Beim Start zurücksetzen" macht aus der gespielten Zelle wieder eine offene.
            spiel.Restart = true;
            Assert.AreEqual(gespielt.Id, kenntnis.InSpiel(spiel, [anna]).Single().Zelle.QuestionBaseId);
        }

        [TestMethod]
        public void TheClosestQuestionOfTheSameCategoryTakesOver()
        {
            var zelle = Zelle(Frage(300));
            var passend = Frage(400);

            Assert.AreSame(passend, Ersatz(zelle, Frage(100), Frage(300, Musik), Frage(500), passend));
        }

        [TestMethod]
        public void NothingUnsuitableIsProposed()
        {
            var zelle = Zelle(Frage(300));
            var liegtSchon = Zelle(Frage(200));
            var ungeprueft = Frage(300);
            ungeprueft.KiUngeprueft = true;
            var bekannt = Frage(300);

            var vorschlag = Fragentausch.Vorschlag(spiel, [zelle],
                [zelle.QuestionBase!, liegtSchon.QuestionBase!, ungeprueft, bekannt, Frage(300, typ: QuestionType.Minigame)], q => q != bekannt);

            Assert.AreEqual(0, vorschlag.Count);
        }

        [TestMethod]
        public void TwoCellsNeverGetTheSameQuestion()
        {
            var zellen = new[] { Zelle(Frage(100)), Zelle(Frage(100)) };
            var eine = Frage(100);

            Assert.AreEqual(1, Fragentausch.Vorschlag(spiel, zellen, [eine], _ => true).Count);
            Assert.AreEqual(2, Fragentausch.Vorschlag(spiel, zellen, [eine, Frage(900)], _ => true).Select(b => b.Frage).Distinct().Count());
        }

        [TestMethod]
        public void ASpecialRuleStaysPlayable()
        {
            spiel.IsTeamGame = true;
            var zelle = Zelle(Frage(100, typ: QuestionType.MultipleChoice), regel: CellSpecialRule.TeamVote);
            var auswahl = Frage(900, typ: QuestionType.MultipleChoice);

            Assert.AreSame(auswahl, Ersatz(zelle, Frage(100), auswahl), "Die Team-Abstimmung braucht Tasten.");
        }

        [TestMethod]
        public void APlayedCellKeepsItsQuestion()
        {
            spiel.Restart = true;

            Assert.IsNull(Ersatz(Zelle(Frage(100), gespielt: true), Frage(100)));
        }
    }
}
