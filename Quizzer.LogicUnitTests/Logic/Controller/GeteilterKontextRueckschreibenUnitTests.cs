using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.Logic.Controller.TypedControllers;

namespace Quizzer.LogicUnitTests.Logic.Controller
{
    /// <summary>
    /// Verkettete Controller teilen einen Kontext, und ein <c>SaveChangesAsync</c> schreibt alles. Dann muss es auch allen
    /// ihre neue RowVersion zurücktragen - sonst scheitert das nächste Speichern derselben Objekte an sich selbst.
    /// </summary>
    [TestClass]
    public class GeteilterKontextRueckschreibenUnitTests
    {
        private Category kategorie = null!;

        [TestInitialize]
        public async Task SetUp()
        {
            kategorie = new Category { Id = Guid.NewGuid(), Designation = $"Kat-{Guid.NewGuid():N}" };

            using var ctrl = new CategoriesController();
            await ctrl.InsertAsync(kategorie);
            await ctrl.SaveChangesAsync();
        }

        [TestCleanup]
        public async Task TearDown()
        {
            using var ctrl = new CategoriesController();
            await ctrl.DeleteAsync(kategorie.Id); // nimmt die Frage mit (CASCADE)
            await ctrl.SaveChangesAsync();
            TestDatabase.ClearDiscardedChanges();
        }

        /// <summary>
        /// Der Weg des Spielaufbaus: nur der erste Controller speichert. Ausgangspunkt ist ein <b>geladenes</b> Spiel - ein
        /// eben angelegtes Objekt ohne RowVersion wird gar nicht auf fremde Änderungen geprüft.
        /// </summary>
        [TestMethod]
        public async Task ObjectsOfAChainedControllerCanBeSavedAgain()
        {
            var id = Guid.NewGuid();

            using (var ctrl = new GamesController())
            using (var ctrlHeaders = new HeadersController(ctrl))
            {
                await ctrl.InsertAsync(new Game { Id = id, Designation = "Start" });
                await ctrlHeaders.InsertAsync(new Header { GameId = id, Index = 1, Designation = "Start" });
                await ctrl.SaveChangesAsync();
            }

            var spiel = await LadeSpielAsync(id);

            for (var i = 0; i < 3; i++)
            {
                spiel.Designation = spiel.Headers[0].Designation = $"Stand {i}";

                using var ctrl = new GamesController();
                using var ctrlHeaders = new HeadersController(ctrl);
                await ctrl.UpsertAsync(spiel);
                await ctrlHeaders.UpsertAsync(spiel.Headers);
                await ctrl.SaveChangesAsync();
            }

            Assert.AreEqual("Stand 2", (await LadeSpielAsync(id)).Headers.Single().Designation);

            using var aufraeumen = new GamesController();
            await aufraeumen.DeleteAsync(id);
            await aufraeumen.SaveChangesAsync();
        }

        /// <summary>Der Weg des Frageneditors: der Controller der Schritte ist beim Speichern schon entsorgt.</summary>
        [TestMethod]
        public async Task StepsOfAQuestionCanBeSavedAgain()
        {
            var id = Guid.NewGuid();
            await SpeichereFrageAsync(new DefaultQuestion
            {
                Id = id, Designation = "Frage", DesignationShort = "F", CategoryId = kategorie.Id,
                Steps = [new QuestionStepResource { Designation = "Start" }],
            });

            var frage = await LadeFrageAsync(id);

            for (var i = 0; i < 3; i++)
            {
                frage.Steps[0].Designation = $"Stand {i}";
                await SpeichereFrageAsync(frage);
            }

            Assert.AreEqual("Stand 2", (await LadeFrageAsync(id)).Steps.Single().Designation);
        }

        private static async Task<Game> LadeSpielAsync(Guid id)
        {
            using var ctrl = new GamesController();
            return (await ctrl.GetAsync(id))!;
        }

        private static async Task<QuestionBase> LadeFrageAsync(Guid id)
        {
            using var ctrl = new QuestionBasesController();
            return (await ctrl.GetAsync(id))!;
        }

        private static async Task SpeichereFrageAsync(QuestionBase frage)
        {
            using var ctrl = new QuestionBasesController();
            await ctrl.SaveWithStepsAsync(frage);
            await ctrl.SaveChangesAsync();
        }
    }
}
