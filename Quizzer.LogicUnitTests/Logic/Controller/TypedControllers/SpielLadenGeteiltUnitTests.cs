using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.Logic.Context;
using Quizzer.Logic.Controller.TypedControllers;

namespace Quizzer.LogicUnitTests.Logic.Controller.TypedControllers
{
    /// <summary>
    /// Ein Spiel lädt seine Listen getrennt, nicht miteinander vervielfacht (AP1).
    /// <para>
    /// <c>GamesController</c> holt Kopfzeilen, Zellen samt Ergebnissen, Plätze und Teams. In <b>einer</b> Abfrage ist die
    /// Zeilenzahl das Produkt aller vier: gemessen am 2026-12-25 dauerte ein gespieltes 10×10-Spiel mit 12 Mitspielern und
    /// 4 Teams 26 s, geteilt 33 ms. Gehalten wird es nicht über eine Zeitgrenze, sondern über die Warnung von EF, die der
    /// Testlauf zur Ausnahme macht (<see cref="DataContext.ThrowOnUnsplitCollections"/>).
    /// </para>
    /// </summary>
    [TestClass]
    public class SpielLadenGeteiltUnitTests
    {
        private const int Breite = 3;
        private const int Hoehe = 2;
        private const int Mitspieler = 3;
        private const int Teams = 2;

        private Category kategorie = null!;
        private Game spiel = null!;
        private readonly List<Player> spieler = [];

        [TestInitialize]
        public async Task SetUp()
        {
            TestDatabase.ClearDiscardedChanges();

            kategorie = new Category { Id = Guid.NewGuid(), Designation = $"Kat-{Guid.NewGuid():N}" };
            spiel = new Game { Id = Guid.NewGuid(), Designation = "Geteilt", Width = Breite, Height = Hoehe, IsTeamGame = true };
            var frage = new DefaultQuestion { Id = Guid.NewGuid(), Designation = "Frage", DesignationShort = "F", CategoryId = kategorie.Id, Points = 100 };

            using var ctrlGames = new GamesController();
            using var ctrlCategories = new CategoriesController(ctrlGames);
            using var ctrlQuestions = new QuestionBasesController(ctrlGames);
            using var ctrlPlayers = new PlayersController(ctrlGames);
            using var ctrlHeaders = new HeadersController(ctrlGames);
            using var ctrlTeams = new GameTeamsController(ctrlGames);
            using var ctrlSeats = new PlayerXGamesController(ctrlGames);
            using var ctrlCells = new GameGridCoordinatesController(ctrlGames);
            using var ctrlResults = new QuestionResultsController(ctrlGames);

            await ctrlCategories.InsertAsync(kategorie);
            await ctrlGames.InsertAsync(spiel);
            await ctrlGames.SaveChangesAsync();

            await ctrlQuestions.InsertAsync(frage);

            for (var i = 1; i <= Breite; i++)
                await ctrlHeaders.InsertAsync(new Header { GameId = spiel.Id, HeaderType = HeaderType.Column, Index = i, Designation = $"S{i}" });

            for (var i = 1; i <= Hoehe; i++)
                await ctrlHeaders.InsertAsync(new Header { GameId = spiel.Id, HeaderType = HeaderType.Row, Index = i, Designation = $"Z{i}" });

            var teams = new List<GameTeam>();

            for (var i = 0; i < Teams; i++)
            {
                teams.Add(new GameTeam { Id = Guid.NewGuid(), GameId = spiel.Id, Name = $"Team {i}", ColorIndex = i, SortOrder = i });
                await ctrlTeams.InsertAsync(teams[i]);
            }

            for (var i = 0; i < Mitspieler; i++)
            {
                spieler.Add(new Player { Id = Guid.NewGuid(), Designation = $"Geteilt-{Guid.NewGuid():N}", DisplayName = $"M{i}" });
                await ctrlPlayers.InsertAsync(spieler[i]);
            }

            await ctrlGames.SaveChangesAsync();

            for (var i = 0; i < Mitspieler; i++)
                await ctrlSeats.InsertAsync(new PlayerXGame { GameId = spiel.Id, PlayerId = spieler[i].Id, GameTeamId = teams[i % Teams].Id });

            var zellen = new List<GameGridCoordinate>();

            for (var y = 0; y < Hoehe; y++)
            {
                for (var x = 0; x < Breite; x++)
                {
                    zellen.Add(new GameGridCoordinate { Id = Guid.NewGuid(), GameId = spiel.Id, X = x, Y = y, QuestionBaseId = frage.Id, IsDone = true });
                    await ctrlCells.InsertAsync(zellen[^1]);
                }
            }

            await ctrlGames.SaveChangesAsync();

            foreach (var zelle in zellen)
            {
                foreach (var einer in spieler)
                {
                    await ctrlResults.InsertAsync(new QuestionResult
                    {
                        GameId = spiel.Id,
                        GameGridCoordinateId = zelle.Id,
                        PlayerId = einer.Id,
                        QuestionBaseId = frage.Id,
                        Score = 100,
                    });
                }
            }

            await ctrlGames.SaveChangesAsync();
        }

        [TestCleanup]
        public async Task TearDown()
        {
            using var ctrlGames = new GamesController();
            using var ctrlPlayers = new PlayersController(ctrlGames);
            using var ctrlCategories = new CategoriesController(ctrlGames);

            await ctrlGames.DeleteAsync(spiel.Id);
            await ctrlGames.SaveChangesAsync();

            await ctrlPlayers.DeleteAsync(spieler.Select(s => s.Id));
            await ctrlCategories.DeleteAsync(kategorie.Id); // nimmt die Frage mit (CASCADE)
            await ctrlGames.SaveChangesAsync();

            TestDatabase.ClearDiscardedChanges();
        }

        /// <summary>
        /// Der Testlauf macht die Warnung zur Ausnahme - sonst prüfte der Test darunter nichts: ohne den Schalter lädt
        /// auch die ungeteilte Abfrage, nur eben vervielfacht.
        /// </summary>
        [TestMethod]
        public void TheTestRunTurnsTheWarningIntoAnError()
        {
            Assert.IsTrue(DataContext.ThrowOnUnsplitCollections);
        }

        [TestMethod]
        public async Task AGameWithAllItsListsLoadsCompleteAndSplit()
        {
            using var ctrl = new GamesController();

            // Wirft hier InvalidOperationException (MultipleCollectionIncludeWarning), sobald AsSplitQuery() fehlt.
            var geladen = await ctrl.GetAsync(spiel.Id);

            Assert.IsNotNull(geladen);
            Assert.HasCount(Breite + Hoehe, geladen.Headers);
            Assert.HasCount(Breite * Hoehe, geladen.GameGridCoordinates);
            Assert.HasCount(Mitspieler, geladen.PlayerXGames);
            Assert.HasCount(Teams, geladen.GameTeams);

            Assert.IsTrue(geladen.GameGridCoordinates.All(z => z.QuestionResults.Count == Mitspieler), "Je Zelle fehlen Ergebnisse.");
            Assert.IsTrue(geladen.GameGridCoordinates.All(z => z.QuestionBase?.Category != null), "Frage oder Kategorie kam nicht mit.");
            Assert.IsTrue(geladen.PlayerXGames.All(p => p.Player != null), "Ein Platz kam ohne seinen Mitspieler.");

            var ergebnisse = geladen.QuestionResults.ToList();

            Assert.HasCount(Breite * Hoehe * Mitspieler, ergebnisse);
            Assert.IsTrue(ergebnisse.All(e => e.Player != null && e.GameGridCoordinate != null && e.QuestionBase != null && e.Game == geladen),
                "Die Rückverweise aus AfterActionAsync fehlen.");

            // Identitätsauflösung bleibt: ein Mitspieler ist über alle Listen dasselbe Objekt.
            Assert.HasCount(Mitspieler, ergebnisse.Select(e => e.Player).Distinct().ToList());
        }
    }
}
