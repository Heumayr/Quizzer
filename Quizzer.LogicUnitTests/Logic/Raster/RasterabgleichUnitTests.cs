using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.Logic.Context;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Logic.Raster;
using Quizzer.LogicUnitTests.Shared;

namespace Quizzer.LogicUnitTests.Logic.Raster
{
    /// <summary>
    /// AP12: der Rasterabgleich ohne Oberfläche - was er anlegt, löscht und stehen lässt, und dass Zellen in einer Abfrage
    /// gelesen werden statt je Zeile. Gezählt werden Befehle, keine Millisekunden.
    /// </summary>
    [TestClass]
    public class RasterabgleichUnitTests
    {
        private Category kategorie = null!;
        private DefaultQuestion frage = null!;
        private Player spieler = null!;
        private Game spiel = null!;

        [TestInitialize]
        public async Task SetUp()
        {
            TestDatabase.ClearDiscardedChanges();

            kategorie = new Category { Id = Guid.NewGuid(), Designation = $"Kat-{Guid.NewGuid():N}" };
            frage = new DefaultQuestion { Id = Guid.NewGuid(), Designation = "Frage", DesignationShort = "F", CategoryId = kategorie.Id, Points = 100 };
            spieler = new Player { Id = Guid.NewGuid(), Designation = $"Raster-{Guid.NewGuid():N}", DisplayName = "M" };
            spiel = new Game { Id = Guid.NewGuid(), Designation = "Raster", Width = 3, Height = 2 };

            using var ctrlGames = new GamesController();
            using var ctrlCategories = new CategoriesController(ctrlGames);
            using var ctrlQuestions = new QuestionBasesController(ctrlGames);
            using var ctrlPlayers = new PlayersController(ctrlGames);

            await ctrlCategories.InsertAsync(kategorie);
            await ctrlQuestions.InsertAsync(frage);
            await ctrlPlayers.InsertAsync(spieler);
            await ctrlGames.InsertAsync(spiel);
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

            await ctrlPlayers.DeleteAsync(spieler.Id);
            await ctrlCategories.DeleteAsync(kategorie.Id); // nimmt die Frage mit (CASCADE)
            await ctrlGames.SaveChangesAsync();

            TestDatabase.ClearDiscardedChanges();
        }

        [TestMethod]
        public async Task AnEmptyGameGetsItsFullGridInDisplayOrder()
        {
            var geladen = await LadeAsync();

            var stand = await Rasterabgleich.ReconcileAsync(geladen);

            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, stand.Columns.Select(h => h.Index).ToList());
            CollectionAssert.AreEqual(new[] { 1, 2 }, stand.Rows.Select(h => h.Index).ToList());
            CollectionAssert.AreEqual(new[] { (0, 0), (0, 1), (0, 2), (1, 0), (1, 1), (1, 2) }, stand.Cells.Select(c => (c.Y, c.X)).ToList());
            Assert.IsTrue(stand.Cells.All(c => c.Game == geladen), "Eine Zelle hängt nicht am Spiel.");

            var gespeichert = await LadeAsync();
            CollectionAssert.AreEquivalent(stand.Cells.Select(c => c.Id).ToList(), gespeichert.GameGridCoordinates.Select(c => c.Id).ToList());
            CollectionAssert.AreEquivalent(geladen.Headers.Select(h => (h.Id, h.Designation)).ToList(), gespeichert.Headers.Select(h => (h.Id, h.Designation)).ToList());
            TestDatabase.ThrowIfChangesWereDiscarded();
        }

        [TestMethod]
        public async Task AnUnchangedGridTouchesTheDatabaseNotAtAll()
        {
            var geladen = await LadeAsync();
            await Rasterabgleich.ReconcileAsync(geladen);

            using var sql = new SqlMitschrift();
            await Rasterabgleich.ReconcileAsync(geladen);

            Assert.AreEqual(0, sql.Count, "Ein vollständiges Raster wurde trotzdem gelesen oder geschrieben.");

            await LadeAsync();
            Assert.AreNotEqual(0, sql.Count, "Die Mitschrift sieht gar nichts - die Null darüber hieße dann nichts.");
        }

        [TestMethod]
        public async Task ShrinkingRemovesOnlyWhatLiesOutside()
        {
            var geladen = await LadeAsync();
            var vorher = await Rasterabgleich.ReconcileAsync(geladen);
            var bleibt = vorher.Cells.Where(c => c.X < 2 && c.Y < 1).Select(c => c.Id).ToList();

            geladen.Width = 2;
            geladen.Height = 1;

            using (var sql = new SqlMitschrift())
            {
                await Rasterabgleich.ReconcileAsync(geladen);

                // Vier Zellen fallen weg: eine Abfrage zählt gespielte, eine liest die Zellen.
                Assert.HasCount(2, sql.Reads("GameGridCoordinate"), "Die wegfallenden Zellen werden einzeln gelesen.");
            }

            var gespeichert = await LadeAsync();
            CollectionAssert.AreEquivalent(bleibt, gespeichert.GameGridCoordinates.Select(c => c.Id).ToList());
            CollectionAssert.AreEquivalent(bleibt, geladen.GameGridCoordinates.Select(c => c.Id).ToList());
            Assert.HasCount(3, gespeichert.Headers);
            Assert.HasCount(3, geladen.Headers);
        }

        /// <summary>Bis AP12 waren die Köpfe schon gelöscht, wenn die Sperre griff - ihre Namen kamen danach als Nummern zurück.</summary>
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task ARefusedShrinkLeavesHeadersAndCellsAlone(bool nurJoker)
        {
            var geladen = await LadeAsync();
            var stand = await Rasterabgleich.ReconcileAsync(geladen);
            stand.Columns[2].Designation = "Geschichte";
            await SpeichereAsync(geladen);
            await SpieleAsync(stand.Cells.Single(c => c.X == 2 && c.Y == 0), nurJoker);

            geladen.Width = 1;

            var fehler = await Assert.ThrowsExactlyAsync<GridShrinkBlockedException>(() => Rasterabgleich.ReconcileAsync(geladen));

            Assert.AreEqual(1, fehler.PlayedCells);
            Assert.HasCount(5, geladen.Headers);
            Assert.HasCount(6, geladen.GameGridCoordinates);

            var gespeichert = await LadeAsync();
            Assert.HasCount(6, gespeichert.GameGridCoordinates);
            Assert.AreEqual("Geschichte", gespeichert.Columns.Single(h => h.Index == 3).Designation);
            TestDatabase.ThrowIfChangesWereDiscarded();
        }

        /// <summary>Eine wegfallende Zelle, die es in der Datenbank schon nicht mehr gibt, hält die übrigen nicht auf.</summary>
        [TestMethod]
        public async Task AnAlreadyMissingCellDoesNotStopTheShrink()
        {
            var geladen = await LadeAsync();
            var stand = await Rasterabgleich.ReconcileAsync(geladen);

            using (var ctrl = new GameGridCoordinatesController())
            {
                await ctrl.DeleteAsync(stand.Cells.Single(c => c.X == 2 && c.Y == 0).Id);
                await ctrl.SaveChangesAsync();
            }

            geladen.Width = 2;
            await Rasterabgleich.ReconcileAsync(geladen);

            Assert.HasCount(4, (await LadeAsync()).GameGridCoordinates);
        }

        /// <summary>Der eigentliche Messwert von AP12: vorher ein SELECT je Zelle bei jedem Öffnen des Spiels.</summary>
        [TestMethod]
        public async Task SavingAllCellsReadsThemInOneQuery()
        {
            var geladen = await LadeAsync();
            await Rasterabgleich.ReconcileAsync(geladen);
            geladen.GameGridCoordinates.ForEach(c => c.QuestionBaseId = frage.Id);

            using (var sql = new SqlMitschrift())
            {
                await SpeichereAsync(geladen);
                Assert.HasCount(1, sql.Reads("GameGridCoordinate"), "Die Zellen werden einzeln gelesen.");
                Assert.HasCount(1, sql.Reads("Header"), "Die Köpfe werden einzeln gelesen.");
            }

            Assert.IsTrue((await LadeAsync()).GameGridCoordinates.All(c => c.QuestionBaseId == frage.Id), "Eine Zelle wurde nicht gespeichert.");
        }

        /// <summary>SQL Server nimmt höchstens 2100 Parameter je Befehl - 50×50 Kennungen liegen darüber.</summary>
        [TestMethod]
        public async Task AGridAboveTheParameterLimitIsBuiltSavedAndShrunk()
        {
            spiel.Width = spiel.Height = 50;
            using (var ctrl = new GamesController())
            {
                await ctrl.UpdateAsync(spiel);
                await ctrl.SaveChangesAsync();
            }

            var geladen = await LadeAsync();
            await Rasterabgleich.ReconcileAsync(geladen);
            geladen.GameGridCoordinates.ForEach(c => c.Phase = 2);
            await SpeichereAsync(geladen);

            var gespeichert = await LadeAsync();
            Assert.HasCount(2500, gespeichert.GameGridCoordinates);
            Assert.IsTrue(gespeichert.GameGridCoordinates.All(c => c.Phase == 2));

            geladen.Width = geladen.Height = 1;
            await Rasterabgleich.ReconcileAsync(geladen);
            Assert.HasCount(1, (await LadeAsync()).GameGridCoordinates);
        }

        /// <summary>Das gemeinsame Lesen darf die Prüfung auf fremde Änderungen nicht aushebeln.</summary>
        [TestMethod]
        public async Task SavingManyStillNoticesAForeignChange()
        {
            var geladen = await LadeAsync();
            await Rasterabgleich.ReconcileAsync(geladen);

            var fremd = await LadeAsync();
            fremd.GameGridCoordinates[0].Phase = 7;
            await SpeichereAsync(fremd);

            geladen.GameGridCoordinates.ForEach(c => c.Phase = 3);

            await Assert.ThrowsExactlyAsync<DbUpdateConcurrencyException>(() => SpeichereAsync(geladen));
            TestDatabase.ClearDiscardedChanges();
        }

        [TestMethod]
        public async Task SavingManyInsertsUnknownOnesAndANewOneOnlyOnce()
        {
            var bekannt = new GameGridCoordinate { Id = Guid.NewGuid(), GameId = spiel.Id, X = 0, Y = 0 };
            var ohneId = new GameGridCoordinate { GameId = spiel.Id, X = 1, Y = 0 };

            using (var ctrl = new GameGridCoordinatesController())
            {
                await ctrl.UpsertAsync([bekannt, ohneId, bekannt, ohneId]);
                await ctrl.SaveChangesAsync();
            }

            CollectionAssert.AreEquivalent(new[] { bekannt.Id, ohneId.Id }, (await LadeAsync()).GameGridCoordinates.Select(c => c.Id).ToList());
        }

        /// <summary>Die Fragenprüfung beim Spielstart: Schritte und Kategorie wie bei <c>GetAsync</c>, aber in einer Abfrage.</summary>
        [TestMethod]
        public async Task ManyQuestionsLoadCompleteInOneQuery()
        {
            var zweite = new DefaultQuestion { Id = Guid.NewGuid(), Designation = "Zweite", DesignationShort = "Z", CategoryId = kategorie.Id, Points = 100 };
            var fehlt = Guid.NewGuid();

            using (var ctrlQuestions = new QuestionBasesController())
            using (var ctrlSteps = new QuestionStepResourcesController(ctrlQuestions))
            {
                await ctrlQuestions.InsertAsync(zweite);
                await ctrlSteps.InsertAsync(new QuestionStepResource { QuestionBaseId = frage.Id, Designation = "Schritt" });
                await ctrlQuestions.SaveChangesAsync();
            }

            using var sql = new SqlMitschrift();
            using var ctrl = new QuestionBasesController();
            var geladen = await ctrl.GetManyAsync([frage.Id, zweite.Id, frage.Id, fehlt, Guid.Empty]);

            Assert.AreEqual(1, sql.Count, "Die Fragen werden einzeln gelesen.");
            CollectionAssert.AreEquivalent(new[] { frage.Id, zweite.Id }, geladen.Keys.ToList());
            Assert.HasCount(1, geladen[frage.Id].Steps, "Die Schritte fehlen - der Prüfer hielte die Frage für leer.");
            Assert.IsTrue(geladen.Values.All(f => f is DefaultQuestion && f.Category != null));
        }

        private async Task<Game> LadeAsync()
        {
            using var ctrl = new GamesController();
            return (await ctrl.GetAsync(spiel.Id))!;
        }

        /// <summary>Speichert wie die Fenster: Köpfe und Zellen über die Sammelmethode.</summary>
        private static async Task SpeichereAsync(Game game)
        {
            using var ctrlHeaders = new HeadersController();
            using var ctrlCells = new GameGridCoordinatesController(ctrlHeaders);

            await ctrlHeaders.UpsertAsync(game.Headers);
            await ctrlCells.UpsertAsync(game.GameGridCoordinates);
            await ctrlHeaders.SaveChangesAsync();
            await ctrlCells.SaveChangesAsync();
        }

        private async Task SpieleAsync(GameGridCoordinate zelle, bool nurJoker)
        {
            await using var db = new DataContext();

            if (nurJoker)
                db.PlayerJokers.Add(new PlayerJoker
                {
                    Id = Guid.NewGuid(), GameId = spiel.Id, PlayerId = spieler.Id, Kind = JokerKind.Double,
                    Reason = "eingelöst", GameGridCoordinateId = zelle.Id, RedeemedAt = DateTimeOffset.Now,
                });
            else
                db.QuestionResults.Add(new QuestionResult
                {
                    Id = Guid.NewGuid(), GameId = spiel.Id, PlayerId = spieler.Id, GameGridCoordinateId = zelle.Id,
                    QuestionBaseId = frage.Id, Score = 100,
                });

            await db.SaveChangesAsync();
        }
    }
}
