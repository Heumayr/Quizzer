using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Logic.Katalog;

namespace Quizzer.LogicUnitTests.Logic.Katalog
{
    /// <summary>
    /// Zusammenführen, Aufräumen und Sammeländerung gegen die Datenbank. Die Gefahr dahinter: die Kategorie nimmt über
    /// CASCADE ihre Fragen mit.
    /// </summary>
    [TestClass]
    public class FragenkatalogUnitTests
    {
        private readonly Category alt = new() { Id = Guid.NewGuid(), Designation = "Alt" };
        private readonly Category neu = new() { Id = Guid.NewGuid(), Designation = "Neu" };
        private readonly Player ich = new() { Id = Guid.NewGuid(), Designation = "Ich", DisplayName = "Ich" };
        private readonly Player andere = new() { Id = Guid.NewGuid(), Designation = "Andere", DisplayName = "Andere" };
        private DefaultQuestion meine = null!, fremde = null!, besitzerlose = null!;
        private OrderingQuestion reihenfolge = null!;

        [TestInitialize]
        public async Task SetUp()
        {
            using var kategorien = new CategoriesController();
            using var fragen = new QuestionBasesController(kategorien);
            using var spieler = new PlayersController(kategorien);
            using var schritte = new QuestionStepResourcesController(kategorien);

            meine = new DefaultQuestion { Id = Guid.NewGuid(), Designation = "Meine", CategoryId = alt.Id, Points = 100, MinusPoints = 50, OwnerPlayerId = ich.Id };
            fremde = new DefaultQuestion { Id = Guid.NewGuid(), Designation = "Fremde", CategoryId = alt.Id, Points = 200, MinusPoints = 50, OwnerPlayerId = andere.Id };
            besitzerlose = new DefaultQuestion { Id = Guid.NewGuid(), Designation = "Alle", CategoryId = alt.Id, Points = 300, MinusPoints = 50 };
            reihenfolge = new OrderingQuestion { Id = Guid.NewGuid(), Designation = "Reihe", CategoryId = neu.Id, Points = 100, MinusPoints = 0 };

            await kategorien.InsertAsync(alt);
            await kategorien.InsertAsync(neu);
            await spieler.InsertAsync(ich);
            await spieler.InsertAsync(andere);

            foreach (var frage in new QuestionBase[] { meine, fremde, besitzerlose, reihenfolge })
                await fragen.InsertAsync(frage);

            await schritte.InsertAsync(new QuestionStepResource { Id = Guid.NewGuid(), QuestionBaseId = meine.Id, StepText = "Hinweis" });
            await kategorien.SaveChangesAsync();
        }

        [TestCleanup]
        public async Task TearDown()
        {
            using var kategorien = new CategoriesController();
            using var fragen = new QuestionBasesController(kategorien);
            using var spieler = new PlayersController(kategorien);

            foreach (var frage in new QuestionBase[] { meine, fremde, besitzerlose, reihenfolge })
                await fragen.DeleteAsync(frage.Id);

            await kategorien.SaveChangesAsync();
            await kategorien.DeleteAsync(alt.Id);
            await kategorien.DeleteAsync(neu.Id);
            await spieler.DeleteAsync(ich.Id);
            await spieler.DeleteAsync(andere.Id);
            await kategorien.SaveChangesAsync();
        }

        private static async Task<QuestionBase?> LadeAsync(QuestionBase frage)
        {
            using var ctrl = new QuestionBasesController();
            return await ctrl.GetAsync(frage.Id);
        }

        private static async Task<bool> GibtEsAsync(Category kategorie)
        {
            using var ctrl = new CategoriesController();
            return await ctrl.GetAsync(kategorie.Id) != null;
        }

        [TestMethod]
        public async Task MergingMovesEveryQuestionWithItsStepsAndRemovesTheSource()
        {
            var ergebnis = await KategorienPflege.MergeAsync(neu.Id, [alt.Id, neu.Id]);

            Assert.AreEqual(new KategorienPflege.Ergebnis(3, 0, 1), ergebnis);
            Assert.IsFalse(await GibtEsAsync(alt), "Die alte Kategorie steht noch da.");
            Assert.IsTrue(await GibtEsAsync(neu), "Das Ziel ist weg, obwohl es mit in der Auswahl stand.");

            foreach (var frage in new QuestionBase[] { meine, fremde, besitzerlose })
                Assert.AreEqual(neu.Id, (await LadeAsync(frage))?.CategoryId, $"„{frage.Designation}“ ging mit der alten Kategorie verloren.");

            Assert.AreEqual(1, (await LadeAsync(meine))!.Steps.Count, "Die Schritte gingen verloren.");
        }

        [TestMethod]
        public async Task AMemberMovesOnlyWhatTheServerWouldAccept()
        {
            var ergebnis = await KategorienPflege.MergeAsync(neu.Id, [alt.Id], mitglied: ich.Id);

            Assert.AreEqual(new KategorienPflege.Ergebnis(2, 1, 0), ergebnis);
            Assert.IsTrue(await GibtEsAsync(alt));
            Assert.AreEqual(neu.Id, (await LadeAsync(meine))!.CategoryId);
            Assert.AreEqual(neu.Id, (await LadeAsync(besitzerlose))!.CategoryId);
            Assert.AreEqual(alt.Id, (await LadeAsync(fremde))!.CategoryId);
        }

        [TestMethod]
        public async Task AMissingTargetChangesNothing()
        {
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => KategorienPflege.MergeAsync(Guid.NewGuid(), [alt.Id]));

            Assert.IsTrue(await GibtEsAsync(alt));
            Assert.AreEqual(alt.Id, (await LadeAsync(meine))!.CategoryId);
        }

        [TestMethod]
        public async Task OnlyEmptyCategoriesAreRemoved()
        {
            Assert.AreEqual(0, await KategorienPflege.DeleteEmptyAsync([alt.Id, neu.Id]));
            Assert.IsNotNull(await LadeAsync(meine), "Eine volle Kategorie wurde samt Fragen entfernt.");

            await KategorienPflege.MergeAsync(neu.Id, [alt.Id], mitglied: ich.Id);
            await SammelaenderungSpeicher.ApplyAsync([fremde.Id], new Sammelaenderung(Kategorie: neu.Id));

            Assert.AreEqual(1, await KategorienPflege.DeleteEmptyAsync([alt.Id, neu.Id]));
            Assert.IsFalse(await GibtEsAsync(alt));
            Assert.IsTrue(await GibtEsAsync(neu));
        }

        [TestMethod]
        public async Task TheCountIncludesEveryOwner()
        {
            var anzahl = await KategorienPflege.CountQuestionsAsync();

            Assert.AreEqual(3, anzahl[alt.Id]);
            Assert.AreEqual(1, anzahl[neu.Id]);
        }

        [TestMethod]
        public async Task ABulkChangeWritesOnlyTheNamedFields()
        {
            var ergebnis = await SammelaenderungSpeicher.ApplyAsync([meine.Id, besitzerlose.Id, reihenfolge.Id],
                new Sammelaenderung(Minuspunkte: 75, Schwierigkeit: Difficulty.Level4));

            Assert.AreEqual(new SammelaenderungSpeicher.Ergebnis(3, 0), ergebnis);

            var gelesen = (await LadeAsync(meine))!;
            Assert.AreEqual((75, Difficulty.Level4, 100, alt.Id), (gelesen.MinusPoints, gelesen.Difficulty, gelesen.Points, gelesen.CategoryId));
            Assert.AreEqual(300, (await LadeAsync(besitzerlose))!.Points, "Die Punkte wurden angeglichen, obwohl niemand sie nannte.");
            Assert.IsNull((await LadeAsync(besitzerlose))!.OwnerPlayerId, "Eine Sammeländerung nimmt keine Frage in Besitz.");
            Assert.AreEqual(0, (await LadeAsync(reihenfolge))!.MinusPoints, "Die Reihenfolgefrage kennt keine Minuspunkte.");
            Assert.AreEqual(50, (await LadeAsync(fremde))!.MinusPoints, "Eine nicht ausgewählte Frage änderte sich.");
        }

        /// <summary>M81: „Angehakte als geprüft kennzeichnen" - und sonst rührt eine Sammeländerung nicht daran.</summary>
        [TestMethod]
        public void TheCheckedMarkIsSetOnlyWhenNamed()
        {
            var frage = new DefaultQuestion { KiUngeprueft = true };

            Assert.IsTrue(new Sammelaenderung(Punkte: 500).Wende(frage));
            Assert.IsTrue(frage.KiUngeprueft);

            Assert.IsTrue(new Sammelaenderung(FaktenGeprueft: true).Wende(frage));
            Assert.IsFalse(frage.KiUngeprueft);
            Assert.IsFalse(new Sammelaenderung(FaktenGeprueft: true).Wende(frage), "Zum zweiten Mal ändert sich nichts.");
        }

        [TestMethod]
        public async Task AMemberLeavesForeignQuestionsAlone()
        {
            var ergebnis = await SammelaenderungSpeicher.ApplyAsync([meine.Id, fremde.Id], new Sammelaenderung(Punkte: 500, Geteilt: true), mitglied: ich.Id);

            Assert.AreEqual(new SammelaenderungSpeicher.Ergebnis(1, 1), ergebnis);
            Assert.AreEqual((500, true), ((await LadeAsync(meine))!.Points, (await LadeAsync(meine))!.IsShared));
            Assert.AreEqual((200, false), ((await LadeAsync(fremde))!.Points, (await LadeAsync(fremde))!.IsShared));
        }
    }
}
