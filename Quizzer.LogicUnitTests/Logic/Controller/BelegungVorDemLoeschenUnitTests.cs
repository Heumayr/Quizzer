using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.LogicUnitTests.Shared;

namespace Quizzer.LogicUnitTests.Logic.Controller
{
    /// <summary>
    /// AP18: welche Spiele das Löschen von Fragen und Mitspielern verhindern - für alle Gewählten in einer Abfrage, und
    /// trotzdem jedem das Seine zugeordnet.
    /// </summary>
    [TestClass]
    public class BelegungVorDemLoeschenUnitTests
    {
        private readonly Category kategorie = new() { Id = Guid.NewGuid(), Designation = $"Kat-{Guid.NewGuid():N}" };
        private DefaultQuestion inBeiden = null!;
        private DefaultQuestion inEinem = null!;
        private DefaultQuestion frei = null!;
        private readonly Player leitetBeide = NeuePerson("Leitung");
        private readonly Player leitetEines = NeuePerson("Zweite Leitung");
        private readonly Player leitetNichts = NeuePerson("Gast");
        private Game abend = null!;
        private Game probe = null!;
        private Game anderes = null!;

        private static Player NeuePerson(string name) => new() { Id = Guid.NewGuid(), Designation = $"{name}-{Guid.NewGuid():N}", DisplayName = name };

        private DefaultQuestion NeueFrage(string name) => new() { Id = Guid.NewGuid(), Designation = name, DesignationShort = name, CategoryId = kategorie.Id };

        private static Game NeuesSpiel(string name, Player leitung) => new() { Id = Guid.NewGuid(), Designation = name, Width = 2, Height = 1, ModeratorPlayerId = leitung.Id };

        [TestInitialize]
        public async Task SetUp()
        {
            TestDatabase.ClearDiscardedChanges();

            (inBeiden, inEinem, frei) = (NeueFrage("Beide"), NeueFrage("Eines"), NeueFrage("Frei"));
            (abend, probe, anderes) = (NeuesSpiel("Abend", leitetBeide), NeuesSpiel("Probe", leitetBeide), NeuesSpiel("Anderes", leitetEines));

            using var games = new GamesController();
            using var categories = new CategoriesController(games);
            using var questions = new QuestionBasesController(games);
            using var players = new PlayersController(games);
            using var cells = new GameGridCoordinatesController(games);

            await categories.InsertAsync(kategorie);
            foreach (var frage in new[] { inBeiden, inEinem, frei })
                await questions.InsertAsync(frage);
            await players.InsertAsync(leitetBeide);
            await players.InsertAsync(leitetEines);
            await players.InsertAsync(leitetNichts);
            await games.InsertAsync(abend);
            await games.InsertAsync(probe);
            await games.InsertAsync(anderes);
            await cells.InsertAsync(new GameGridCoordinate { Id = Guid.NewGuid(), GameId = abend.Id, X = 1, Y = 1, QuestionBaseId = inBeiden.Id });
            await cells.InsertAsync(new GameGridCoordinate { Id = Guid.NewGuid(), GameId = abend.Id, X = 2, Y = 1, QuestionBaseId = inEinem.Id });
            await cells.InsertAsync(new GameGridCoordinate { Id = Guid.NewGuid(), GameId = probe.Id, X = 1, Y = 1, QuestionBaseId = inBeiden.Id });
            // Dieselbe Frage zweimal im selben Spiel: genannt wird es einmal.
            await cells.InsertAsync(new GameGridCoordinate { Id = Guid.NewGuid(), GameId = probe.Id, X = 2, Y = 1, QuestionBaseId = inBeiden.Id });
            await games.SaveChangesAsync();
        }

        [TestCleanup]
        public async Task TearDown()
        {
            using var games = new GamesController();
            using var players = new PlayersController(games);
            using var categories = new CategoriesController(games);

            await games.DeleteAsync(abend.Id);
            await games.DeleteAsync(probe.Id);
            await games.DeleteAsync(anderes.Id);
            await games.SaveChangesAsync();

            await players.DeleteAsync(leitetBeide.Id);
            await players.DeleteAsync(leitetEines.Id);
            await players.DeleteAsync(leitetNichts.Id);
            await categories.DeleteAsync(kategorie.Id); // nimmt die Fragen mit (CASCADE)
            await games.SaveChangesAsync();
        }

        [TestMethod]
        public async Task EveryQuestionGetsItsOwnGamesInOneQuery()
        {
            using var sql = new SqlMitschrift();
            using var cells = new GameGridCoordinatesController();

            var spiele = await cells.GameNamesUsingQuestionsAsync([inBeiden.Id, inEinem.Id, frei.Id, Guid.Empty]);

            Assert.AreEqual(1, sql.Count);
            CollectionAssert.AreEquivalent(new[] { inBeiden.Id, inEinem.Id }, spiele.Keys.ToList(), "Eine freie Frage gälte als belegt.");
            CollectionAssert.AreEqual(new[] { "Abend", "Probe" }, spiele[inBeiden.Id]);
            CollectionAssert.AreEqual(new[] { "Abend" }, spiele[inEinem.Id]);
        }

        [TestMethod]
        public async Task EveryModeratorGetsTheirOwnGamesInOneQuery()
        {
            using var sql = new SqlMitschrift();
            using var games = new GamesController();

            var spiele = await games.GameNamesModeratedByAsync([leitetBeide.Id, leitetEines.Id, leitetNichts.Id, Guid.Empty]);

            Assert.AreEqual(1, sql.Count);
            CollectionAssert.AreEquivalent(new[] { leitetBeide.Id, leitetEines.Id }, spiele.Keys.ToList(), "Wer nichts leitet, gälte als Spielleitung.");
            CollectionAssert.AreEqual(new[] { "Abend", "Probe" }, spiele[leitetBeide.Id]);
            CollectionAssert.AreEqual(new[] { "Anderes" }, spiele[leitetEines.Id]);
        }
    }
}
