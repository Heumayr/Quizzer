using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Anzeige;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.Logic.Controller.TypedControllers;

namespace Quizzer.LogicUnitTests.Logic.Controller.TypedControllers
{
    /// <summary>Was die Spieleliste neben dem Namen zeigt (M75, FP10).</summary>
    [TestClass]
    public class SpielUebersichtUnitTests
    {
        [TestMethod]
        public async Task TheListCountsQuestionsAndNamesThePlayers()
        {
            using var spiele = new GamesController();
            using var kategorien = new CategoriesController(spiele);
            using var fragen = new QuestionBasesController(spiele);
            using var spieler = new PlayersController(spiele);
            using var plaetze = new PlayerXGamesController(spiele);
            using var zellen = new GameGridCoordinatesController(spiele);

            var kategorie = new Category { Id = Guid.NewGuid(), Designation = $"Kat-{Guid.NewGuid():N}" };
            var spiel = new Game { Id = Guid.NewGuid(), Designation = "Uebersicht", Width = 3, Height = 1 };
            var leer = new Game { Id = Guid.NewGuid(), Designation = "Leer", Width = 1, Height = 1 };
            var frage = new DefaultQuestion { Id = Guid.NewGuid(), Designation = "F", CategoryId = kategorie.Id };
            var mitAnzeige = new Player { Id = Guid.NewGuid(), Designation = $"x-{Guid.NewGuid():N}", DisplayName = "Zoe" };
            var ohneAnzeige = new Player { Id = Guid.NewGuid(), Designation = $"Anna-{Guid.NewGuid():N}", DisplayName = "" };

            await kategorien.InsertAsync(kategorie);
            await spiele.InsertAsync(spiel);
            await spiele.InsertAsync(leer);
            await spieler.InsertAsync(mitAnzeige);
            await spieler.InsertAsync(ohneAnzeige);
            await spiele.SaveChangesAsync();
            await fragen.InsertAsync(frage);
            await spiele.SaveChangesAsync();

            foreach (var id in new[] { mitAnzeige.Id, ohneAnzeige.Id })
                await plaetze.InsertAsync(new PlayerXGame { GameId = spiel.Id, PlayerId = id });

            await zellen.InsertAsync(new GameGridCoordinate { Id = Guid.NewGuid(), GameId = spiel.Id, X = 0, QuestionBaseId = frage.Id, IsDone = true });
            await zellen.InsertAsync(new GameGridCoordinate { Id = Guid.NewGuid(), GameId = spiel.Id, X = 1, QuestionBaseId = frage.Id });
            await zellen.InsertAsync(new GameGridCoordinate { Id = Guid.NewGuid(), GameId = spiel.Id, X = 2 });
            await spiele.SaveChangesAsync();

            try
            {
                var stand = await spiele.UebersichtJeSpielAsync();

                Assert.AreEqual((2, 1), (stand[spiel.Id].Fragen, stand[spiel.Id].Gespielt));
                CollectionAssert.AreEqual(new[] { ohneAnzeige.Designation, "Zoe" }, stand[spiel.Id].Mitspieler.ToArray());
                Assert.IsFalse(stand.ContainsKey(leer.Id));
            }
            finally
            {
                using var raeumer = new GamesController();
                using var raeumeSpieler = new PlayersController(raeumer);
                using var raeumeKategorien = new CategoriesController(raeumer);

                await raeumer.DeleteAsync(spiel.Id);
                await raeumer.DeleteAsync(leer.Id);
                await raeumer.SaveChangesAsync();
                await raeumeSpieler.DeleteAsync([mitAnzeige.Id, ohneAnzeige.Id]);
                await raeumeKategorien.DeleteAsync(kategorie.Id); // nimmt die Frage mit (CASCADE)
                await raeumer.SaveChangesAsync();
            }
        }

        [TestMethod]
        [DataRow(GameState.Building, 0, "in Vorbereitung")]
        [DataRow(GameState.InProgress, 0, "läuft")]
        [DataRow(GameState.InProgress, 3, "läuft, 3 von 8 gespielt")]
        [DataRow(GameState.Finished, 8, "beendet")]
        public void TheStateIsSpelledOut(GameState stand, int gespielt, string erwartet)
            => Assert.AreEqual(erwartet, new SpielUebersicht(8, gespielt, []).StandText(stand));
    }
}
