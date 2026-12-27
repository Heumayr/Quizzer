using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions.Spielaufbau;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Logic.Spielaufbau;

namespace Quizzer.LogicUnitTests.Logic.Spielaufbau
{
    /// <summary>Spiele anlegen, duplizieren und mit KI-Entwürfen füllen, gegen die Testdatenbank.</summary>
    [TestClass]
    public class SpielanlageUnitTests
    {
        private readonly string marke = Guid.NewGuid().ToString("N")[..8];
        private readonly List<Guid> spiele = [];
        private Category kategorie = null!;
        private DefaultQuestion frage = null!;
        private Player spieler = null!;
        private Game vorlage = null!;

        [TestInitialize]
        public async Task SetUp()
        {
            TestDatabase.ClearDiscardedChanges();

            kategorie = new Category { Id = Guid.NewGuid(), Designation = $"Kat-{marke}" };
            frage = new DefaultQuestion { Id = Guid.NewGuid(), Designation = "Frage", DesignationShort = "F", CategoryId = kategorie.Id, Points = 100 };
            spieler = new Player { Id = Guid.NewGuid(), Designation = $"Anna-{marke}", DisplayName = "Anna" };
            vorlage = new Game
            {
                Id = Guid.NewGuid(), Designation = $"Vorlage-{marke}", Width = 1, Height = 2, State = GameState.Finished, Phase = 3,
                PhaseMultiplier = 2, CurrentRound = 7, IsTeamGame = true, Restart = true, CurrentChoosingPlayerId = spieler.Id,
            };
            var gespielt = new GameGridCoordinate
            {
                Id = Guid.NewGuid(), GameId = vorlage.Id, QuestionBaseId = frage.Id, IsDone = true, Phase = 3,
                PlayedAt = DateTimeOffset.Now, SpecialRule = CellSpecialRule.Stake, SpecialRuleAnnounced = true,
            };
            var team = new GameTeam { Id = Guid.NewGuid(), GameId = vorlage.Id, Name = "Rot", ColorIndex = 5, SpeakerTurn = 4 };

            using var games = new GamesController();
            using var categories = new CategoriesController(games);
            using var questions = new QuestionBasesController(games);
            using var players = new PlayersController(games);
            using var headers = new HeadersController(games);
            using var cells = new GameGridCoordinatesController(games);
            using var seats = new PlayerXGamesController(games);
            using var teams = new GameTeamsController(games);
            using var results = new QuestionResultsController(games);

            await categories.InsertAsync(kategorie);
            await questions.InsertAsync(frage);
            await players.InsertAsync(spieler);
            await games.InsertAsync(vorlage);
            await headers.InsertAsync(new Header { Id = Guid.NewGuid(), GameId = vorlage.Id, HeaderType = HeaderType.Column, Index = 1, Designation = "Berge" });
            await cells.InsertAsync(gespielt);
            await cells.InsertAsync(new GameGridCoordinate { Id = Guid.NewGuid(), GameId = vorlage.Id, Y = 1 });
            await teams.InsertAsync(team);
            await seats.InsertAsync(new PlayerXGame { Id = Guid.NewGuid(), GameId = vorlage.Id, PlayerId = spieler.Id, GameTeamId = team.Id });
            await results.InsertAsync(new QuestionResult
            {
                Id = Guid.NewGuid(), PlayerId = spieler.Id, GameId = vorlage.Id, GameGridCoordinateId = gespielt.Id, QuestionBaseId = frage.Id, Score = 300,
            });
            await games.SaveChangesAsync();
            spiele.Add(vorlage.Id);
        }

        [TestCleanup]
        public async Task TearDown()
        {
            using var games = new GamesController();
            using var players = new PlayersController(games);
            using var categories = new CategoriesController(games);

            foreach (var id in spiele)
            {
                await games.DeleteAsync(id);
                await games.SaveChangesAsync();
            }

            await players.DeleteAsync(spieler.Id);

            foreach (var eigene in (await categories.GetAllAsync()).Where(k => k.Designation.Contains(marke)))
                await categories.DeleteAsync(eigene.Id); // nimmt die Fragen mit (CASCADE)

            await games.SaveChangesAsync();
            TestDatabase.ClearDiscardedChanges();
        }

        private static async Task<Game> LadeAsync(Guid id)
        {
            using var ctrl = new GamesController();
            return await ctrl.GetAsync(id) ?? throw new AssertFailedException("Das Spiel steht nicht in der Datenbank.");
        }

        private async Task<Game> KopiereAsync(bool mitFragen, bool mitTeams)
        {
            var kopie = await Spielanlage.DuplicateAsync(vorlage.Id, new($"Kopie-{marke}", mitFragen, mitTeams));
            spiele.Add(kopie.Id);
            return await LadeAsync(kopie.Id);
        }

        [TestMethod]
        public async Task ACopyIsReadyToPlayAndSharesTheQuestions()
        {
            var fragenVorher = await FragenzahlAsync();

            var kopie = await KopiereAsync(mitFragen: true, mitTeams: true);

            Assert.AreEqual(fragenVorher, await FragenzahlAsync(), "Das Duplizieren hat Fragen verdoppelt.");
            Assert.AreEqual((GameState.Building, 1, 1, false, Guid.Empty),
                (kopie.State, kopie.Phase, kopie.CurrentRound, kopie.Restart, kopie.CurrentChoosingPlayerId));
            Assert.AreEqual(2, kopie.PhaseMultiplier);
            Assert.AreEqual("Berge", kopie.Columns.Single().Designation);
            Assert.AreEqual(0, kopie.PlayerXGames.Count + kopie.QuestionResults.Count());

            var zelle = kopie.SpielbareZellen.Single();
            Assert.AreEqual((frage.Id, false, 1, CellSpecialRule.Stake), (zelle.QuestionBaseId, zelle.IsDone, zelle.Phase, zelle.SpecialRule));
            Assert.IsNull(zelle.PlayedAt);
            Assert.IsTrue(zelle.CurrentPoints > 0);

            var team = kopie.GameTeams.Single();
            Assert.AreEqual(("Rot", 5, 0), (team.Name, team.ColorIndex, team.SpeakerTurn));
            TestDatabase.ThrowIfChangesWereDiscarded();
        }

        [TestMethod]
        public async Task ACopyWithoutQuestionsKeepsOnlyTheFrame()
        {
            var kopie = await KopiereAsync(mitFragen: false, mitTeams: false);

            Assert.AreEqual(2, kopie.GameGridCoordinates.Count);
            Assert.IsFalse(kopie.SpielbareZellen.Any());
            Assert.IsTrue(kopie.GameGridCoordinates.All(c => c.SpecialRule == CellSpecialRule.None && c.CurrentPoints == 0));
            Assert.AreEqual("Berge", kopie.Columns.Single().Designation);
            Assert.AreEqual(0, kopie.GameTeams.Count);
        }

        [TestMethod]
        public async Task TheOriginalStaysAsItWas()
        {
            await KopiereAsync(mitFragen: true, mitTeams: true);

            var original = await LadeAsync(vorlage.Id);

            Assert.AreEqual((GameState.Finished, 3, 1, 1), (original.State, original.Phase, original.PlayerXGames.Count, original.QuestionResults.Count()));
        }

        [TestMethod]
        public async Task TheStockKnowsWhatWasPlayedAndWhatIsPlanned()
        {
            var fremd = await Spielanlage.LoadStockAsync();
            var eigen = await Spielanlage.LoadStockAsync(vorlage.Id);

            Assert.AreEqual(1, fremd.Fragen.Single(q => q.Id == frage.Id).Statistik.Gespielt);
            Assert.IsTrue(fremd.Verplant.Contains(frage.Id));
            Assert.IsFalse(eigen.Verplant.Contains(frage.Id), "Das eigene Spielfeld zählt als fremdes.");
        }

        [TestMethod]
        public async Task ABuiltGameIsStoredCompletely()
        {
            var entwurf = Spielentwurf.Baue(new($"Neu-{marke}", 2, [kategorie]), await Spielanlage.LoadStockAsync());
            spiele.Add(entwurf.Spiel.Id);

            await Spielanlage.InsertAsync(entwurf.Spiel);
            var geladen = await LadeAsync(entwurf.Spiel.Id);

            Assert.AreEqual((2, 3, 1), (geladen.GameGridCoordinates.Count, geladen.Headers.Count, geladen.SpielbareZellen.Count()));
            Assert.AreEqual(entwurf.Spiel.SpielbareZellen.Single().CurrentPoints, geladen.SpielbareZellen.Single().CurrentPoints);
            TestDatabase.ThrowIfChangesWereDiscarded();
        }

        [TestMethod]
        public async Task ANewGameBringsItsQuestionsAndMissingCategoriesAlong()
        {
            var auftrag = new KiSpielauftrag($"Themen-{marke}", [new KiSpielthema(kategorie.Designation), new KiSpielthema($"Vulkane-{marke}")], 2);
            var fragen = KiSpielplan.Plane(auftrag).Where(z => (z.X, z.Y) != (0, 1)).Select(z => (Zelle: z, Frage: (QuestionBase)new DefaultQuestion
            {
                Id = Guid.NewGuid(), Designation = $"Neu {z.X}{z.Y}", DesignationShort = "N", QuestionText = "?", KiUngeprueft = true,
                Steps = [new QuestionStepResource { Id = Guid.NewGuid(), StepText = "Ätna", IsFinish = true, IsResult = true }],
            })).ToList();
            var spiel = KiSpielplan.Spiel(auftrag, fragen);
            spiele.Add(spiel.Id);

            await Spielanlage.InsertAsync(spiel, [.. fragen.Select(f => (f.Zelle.Thema.Titel, f.Frage))]);
            var geladen = await LadeAsync(spiel.Id);

            CollectionAssert.AreEquivalent(
                new[] { ($"{kategorie.Designation}", 100), ($"Vulkane-{marke}", 100), ($"Vulkane-{marke}", 200) },
                geladen.SpielbareZellen.Select(c => (c.QuestionBase!.Category!.Designation, c.CurrentPoints)).ToList());
            Assert.AreEqual(kategorie.Id, geladen.SpielbareZellen.Single(c => c.X == 0).QuestionBase!.CategoryId, "Eine vorhandene Kategorie wird benutzt, nicht verdoppelt.");

            using var ctrl = new QuestionBasesController();
            Assert.AreEqual("Ätna", (await ctrl.GetAsync(fragen[0].Frage.Id))!.Steps.Single().StepText);
            TestDatabase.ThrowIfChangesWereDiscarded();
        }

        [TestMethod]
        public async Task DraftsAreStoredWithTheirStepsUnderANewCategory()
        {
            var spiel = await LadeAsync(vorlage.Id);
            var zelle = spiel.GameGridCoordinates.Single(c => !c.HatFrage);
            var entwurf = new DefaultQuestion
            {
                Id = Guid.NewGuid(), Designation = "Entwurf", DesignationShort = "E", Points = 200, KiUngeprueft = true,
                Steps = [new QuestionStepResource { Id = Guid.NewGuid(), StepText = "Ätna", IsFinish = true, IsResult = true }],
            };
            var spalte = new Lueckenspalte(0, $"Vulkane-{marke}", null, [zelle]);

            await Spielanlage.StoreDraftsAsync(spiel, [(spalte, new(zelle, entwurf))]);

            Assert.IsTrue(zelle.HatFrage && zelle.CurrentPoints > 0, "Das Spiel im Speicher weiß nichts von der Belegung.");
            var gespeichert = (await LadeAsync(vorlage.Id)).GameGridCoordinates.Single(c => c.Id == zelle.Id);
            Assert.AreEqual(entwurf.Id, gespeichert.QuestionBaseId);
            Assert.AreEqual($"Vulkane-{marke}", gespeichert.QuestionBase!.Category!.Designation);

            using var ctrl = new QuestionBasesController();
            var frisch = await ctrl.GetAsync(entwurf.Id);
            Assert.IsTrue(frisch!.KiUngeprueft);
            Assert.AreEqual("Ätna", frisch.Steps.Single().StepText);

            // Die Zelle muss danach wieder speicherbar sein (RowVersion nachgezogen).
            using var cells = new GameGridCoordinatesController();
            await cells.UpsertAsync(zelle);
            await cells.SaveChangesAsync();
            TestDatabase.ThrowIfChangesWereDiscarded();
        }

        [TestMethod]
        public async Task WhoSatAtTheTableKnowsTheQuestionsOfAnotherGame()
        {
            using var cells = new GameGridCoordinatesController();
            var alle = await cells.FragenkenntnisAsync(ohneSpiel: null);

            Assert.IsTrue(alle.Kennt(spieler.Id, frage.Id));
            Assert.IsFalse(alle.Kennt(Guid.NewGuid(), frage.Id));
            Assert.IsFalse((await cells.FragenkenntnisAsync(vorlage.Id)).Kennt(spieler.Id, frage.Id), "Das eigene Spiel zählt mit.");
        }

        [TestMethod]
        public async Task WhoLedTheGameKnowsItsQuestions()
        {
            var geleitet = await KopiereAsync(mitFragen: true, mitTeams: false);
            geleitet.ModeratorPlayerId = spieler.Id;
            geleitet.SpielbareZellen.Single().IsDone = true;
            using (var games = new GamesController())
            using (var cells = new GameGridCoordinatesController(games))
            {
                await games.UpdateAsync(geleitet);
                await cells.UpsertAsync(geleitet.SpielbareZellen.Single());
                await games.SaveChangesAsync();
            }

            using var ctrl = new GameGridCoordinatesController();

            Assert.IsTrue((await ctrl.FragenkenntnisAsync(vorlage.Id)).Kennt(spieler.Id, frage.Id));
        }

        [TestMethod]
        public async Task AQuestionInAnOpenCellIsNotKnownYet()
        {
            var kopie = await KopiereAsync(mitFragen: true, mitTeams: false);
            using (var seats = new PlayerXGamesController())
            {
                await seats.InsertAsync(new PlayerXGame { Id = Guid.NewGuid(), GameId = kopie.Id, PlayerId = spieler.Id });
                await seats.SaveChangesAsync();
            }

            using var cells = new GameGridCoordinatesController();

            Assert.IsFalse((await cells.FragenkenntnisAsync(vorlage.Id)).Kennt(spieler.Id, frage.Id));
        }

        [TestMethod]
        public async Task AnExchangedQuestionBringsItsOwnPoints()
        {
            var spiel = await KopiereAsync(mitFragen: true, mitTeams: false);
            var zelle = spiel.SpielbareZellen.Single();
            var neu = new DefaultQuestion { Id = Guid.NewGuid(), Designation = "Neu", DesignationShort = "N", CategoryId = kategorie.Id, Points = 250 };
            using (var questions = new QuestionBasesController())
            {
                await questions.InsertAsync(neu);
                await questions.SaveChangesAsync();
            }

            var vorher = zelle.CurrentPoints;
            await Spielanlage.TauscheFragenAsync(spiel, [new(zelle, neu)]);

            var gespeichert = (await LadeAsync(spiel.Id)).SpielbareZellen.Single();
            Assert.AreEqual((neu.Id, neu.Id), (zelle.QuestionBaseId, gespeichert.QuestionBaseId));
            Assert.AreEqual(vorher * 250 / 100, gespeichert.CurrentPoints);
            Assert.AreEqual(gespeichert.CurrentPoints, zelle.CurrentPoints);
            TestDatabase.ThrowIfChangesWereDiscarded();
        }

        private static async Task<int> FragenzahlAsync()
        {
            using var ctrl = new QuestionBasesController();
            return await ctrl.CountAsync();
        }
    }
}
