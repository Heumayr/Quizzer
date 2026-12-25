using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Views;
using Quizzer.Views.Fragenkatalog;

namespace Quizzer.UnitTests.Views.Fragenkatalog
{
    /// <summary>„Auswahl ändern" in der Fragenliste und das Zusammenführen in der Kategorienliste.</summary>
    [TestClass]
    public class SammelwegeUnitTests
    {
        private RecordingUserPrompt prompt = null!;
        private TestGameBuilder world = null!;
        private Category zweite = null!;

        [TestInitialize]
        public async Task SetUp()
        {
            UserPrompt.Current = prompt = new RecordingUserPrompt(answer: true);
            world = await TestGameBuilder.CreateAsync(QuestionType.Default, normalStepCount: 1);
            zweite = new Category { Id = Guid.NewGuid(), Designation = "Zweite " + Guid.NewGuid().ToString("N")[..6] };

            using var ctrl = new CategoriesController();
            await ctrl.InsertAsync(zweite);
            await ctrl.SaveChangesAsync();
        }

        [TestCleanup]
        public async Task TearDown()
        {
            Schreibrecht.MitgliedFuerTests = null;
            await world.DisposeAsync();

            using (var ctrl = new CategoriesController())
            {
                await ctrl.DeleteAsync(zweite.Id);
                await ctrl.SaveChangesAsync();
            }

            UserPrompt.Reset();
        }

        private async Task<QuestionBase> FrageAsync()
        {
            using var ctrl = new QuestionBasesController();
            return (await ctrl.GetAsync(world.Question.Id))!;
        }

        private static async Task<Category?> KategorieAsync(Guid id)
        {
            using var ctrl = new CategoriesController();
            return await ctrl.GetAsync(id);
        }

        [TestMethod]
        public async Task OnlyTickedFieldsAreWritten()
        {
            var neuGeladen = 0;
            var vm = new SammelaenderungViewModel(() => [world.Question], () => { neuGeladen++; return Task.CompletedTask; });

            vm.Zeige = _ =>
            {
                Assert.IsFalse(vm.KannUebernehmen, "Ohne Haken lässt sich nichts übernehmen.");
                Assert.AreEqual(("100", world.Category.Id), (vm.Punkte, vm.Kategorie?.Id), "Der gemeinsame Stand ist nicht vorbelegt.");

                vm.AendertPunkte = true;
                vm.Punkte = "viele";
                Assert.IsFalse(vm.KannUebernehmen, "Ein Wort galt als Punktzahl.");

                vm.Punkte = "250";
                vm.Schwierigkeit = Difficulty.Level9; // ohne Haken
            };

            await TestEnvironment.RunCommandAsync(vm.OeffnenCommand);
            await TestEnvironment.RunCommandAsync(vm.UebernehmenCommand);

            var frage = await FrageAsync();
            Assert.AreEqual((250, world.Question.Difficulty, 1), (frage.Points, frage.Difficulty, neuGeladen));
        }

        [TestMethod]
        public async Task WithoutASelectionNothingOpens()
        {
            var vm = new SammelaenderungViewModel(() => [], () => Task.CompletedTask) { Zeige = _ => Assert.Fail("Das Fenster ging ohne Auswahl auf.") };

            await TestEnvironment.RunCommandAsync(vm.OeffnenCommand);

            Assert.AreEqual(1, prompt.Informs.Count);
        }

        private async Task<CategoriesViewModel> KategorienlisteAsync(params Guid[] ausgewaehlt)
        {
            var vm = new CategoriesViewModel();
            await vm.LoadForTestAsync();

            foreach (var kategorie in vm.Categories.Where(k => ausgewaehlt.Contains(k.Id)))
                vm.Pflege.Ausgewaehlte.Add(kategorie);

            return vm;
        }

        [TestMethod]
        public async Task MergingSuggestsTheFullerCategoryAndKeepsTypedNames()
        {
            var vm = await KategorienlisteAsync(zweite.Id, world.Category.Id);

            Assert.AreEqual(world.Category.Id, vm.Pflege.Ziel?.Id, "Vorgeschlagen ist nicht die Kategorie mit den meisten Fragen.");

            vm.Pflege.Ziel = vm.Pflege.Ziele.Single(k => k.Id == zweite.Id);
            vm.Pflege.Ziel.Designation = "Getippt " + zweite.Designation;
            await TestEnvironment.RunCommandAsync(vm.Pflege.ZusammenfuehrenCommand);

            StringAssert.Contains(prompt.Confirms.Single().Message, "(1 Frage)");
            Assert.AreEqual(zweite.Id, (await FrageAsync()).CategoryId);
            Assert.IsNull(await KategorieAsync(world.Category.Id));
            Assert.AreEqual("Getippt " + zweite.Designation, (await KategorieAsync(zweite.Id))?.Designation, "Der getippte Name ging beim Neuladen verloren.");
            Assert.AreEqual(1, vm.Categories.Single(k => k.Id == zweite.Id).Fragenzahl);
        }

        [TestMethod]
        public async Task RemovingEmptyOnesTouchesOnlyTheSelection()
        {
            var vm = await KategorienlisteAsync(world.Category.Id);
            await TestEnvironment.RunCommandAsync(vm.Pflege.LeereEntfernenCommand);

            Assert.AreEqual(0, prompt.Confirms.Count);
            StringAssert.Contains(prompt.Informs.Single().Message, "liegen noch Fragen");
            Assert.IsNotNull(await KategorieAsync(zweite.Id));

            vm = await KategorienlisteAsync(world.Category.Id, zweite.Id);
            await TestEnvironment.RunCommandAsync(vm.Pflege.LeereEntfernenCommand);

            Assert.IsNull(await KategorieAsync(zweite.Id));
            Assert.IsNotNull(await KategorieAsync(world.Category.Id));
        }

        [TestMethod]
        public async Task AMemberIsToldThatOnlyTheAdminRemoves()
        {
            Schreibrecht.MitgliedFuerTests = Guid.NewGuid();
            var vm = await KategorienlisteAsync(zweite.Id);

            await TestEnvironment.RunCommandAsync(vm.Pflege.LeereEntfernenCommand);

            StringAssert.Contains(prompt.Informs.Single().Message, "Admin");
            Assert.IsNotNull(await KategorieAsync(zweite.Id));
        }
    }
}
