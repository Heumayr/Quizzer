using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Views;
using Quizzer.Views.Spielaufbau;
using System.Windows;
using System.Windows.Controls;

namespace Quizzer.UnitTests.Views.Spielaufbau
{
    /// <summary>Assistent und Duplizieren (M51, Nummern 9 und 10) - die ViewModels der beiden Dialoge.</summary>
    [TestClass]
    public class NeuesSpielUnitTests
    {
        private readonly List<Guid> angelegt = [];
        private TestGameBuilder world = null!;

        [TestInitialize]
        public async Task SetUp()
        {
            UserPrompt.Current = new RecordingUserPrompt(answer: true);
            world = await TestGameBuilder.CreateAsync(QuestionType.Default);
        }

        [TestCleanup]
        public async Task TearDown()
        {
            using (var ctrl = new GamesController())
            {
                foreach (var id in angelegt)
                    await ctrl.DeleteAsync(id);

                await ctrl.SaveChangesAsync();
            }

            await world.DisposeAsync();
            UserPrompt.Reset();
        }

        private async Task<(NewGameWizardViewModel Vm, NewGameWizardViewModel.Kategoriewahl Eigene)> AssistentAsync()
        {
            var vm = new NewGameWizardViewModel();
            await vm.LoadAsync();
            return (vm, vm.Kategorien.Single(k => k.Kategorie.Id == world.Category.Id));
        }

        [TestMethod]
        public async Task TheOrderOfTickingIsTheOrderOfTheColumns()
        {
            var fremd = new Category { Id = Guid.NewGuid(), Designation = $"Zweite-{Guid.NewGuid():N}"[..14] };
            using (var ctrl = new CategoriesController())
            using (var fragen = new QuestionBasesController(ctrl))
            {
                await ctrl.InsertAsync(fremd);
                await fragen.InsertAsync(new DataModels.Models.QuestionTypes.DefaultQuestion { Id = Guid.NewGuid(), Designation = "X", DesignationShort = "X", CategoryId = fremd.Id });
                await ctrl.SaveChangesAsync();
            }

            try
            {
                var (vm, eigene) = await AssistentAsync();
                var zweite = vm.Kategorien.Single(k => k.Kategorie.Id == fremd.Id);

                zweite.Gewaehlt = true;
                eigene.Gewaehlt = true;
                Assert.AreEqual((1, 2), (zweite.Spalte, eigene.Spalte));

                zweite.Gewaehlt = false;
                Assert.AreEqual((0, 1), (zweite.Spalte, eigene.Spalte), "Nach dem Abwaehlen ruecken die uebrigen nicht nach.");
            }
            finally
            {
                using var ctrl = new CategoriesController();
                await ctrl.DeleteAsync(fremd.Id);
                await ctrl.SaveChangesAsync();
            }
        }

        [TestMethod]
        public async Task TheWizardShowsWhatIsMissingAndThenCreatesTheGame()
        {
            var (vm, eigene) = await AssistentAsync();

            Assert.IsFalse(vm.CreateCommand.CanExecute(null), "Ohne Kategorie laesst sich ein Spiel anlegen.");
            StringAssert.Contains(vm.Vorschau, "ankreuzen");

            eigene.Gewaehlt = true;
            vm.Zeilen = 3;
            StringAssert.Contains(vm.Vorschau, "1 von 3");
            Assert.IsTrue(vm.Hinweise.Count > 0, "Zwei Zellen bleiben leer, und niemand sagt es.");

            await vm.CreateAsync();
            angelegt.Add(vm.Angelegt!.Id);

            var aufbau = new EditGameViewModel();
            await aufbau.LoadModel(vm.Angelegt.Id);
            Assert.AreEqual((1, 3, 3), (aufbau.Raster.Width, aufbau.Raster.Height, aufbau.Zellen.Count));
            Assert.AreEqual(world.Question.Id, aufbau.Zellen.Single(z => z.HatFrage).QuestionBaseId);
            Assert.AreEqual(world.Category.Designation, aufbau.Raster.GameGridVMs.ColumnHeaderVMs[0].Text);
        }

        /// <summary>Die Frage der Testwelt liegt schon auf einem Spielfeld - als „neu" zählt sie nicht.</summary>
        [TestMethod]
        public async Task QuestionsPlannedElsewhereAreNotCountedAsNew()
        {
            var (_, eigene) = await AssistentAsync();

            Assert.AreEqual((0, "0 neu von 1"), (eigene.Neu, eigene.Bestand));
        }

        [TestMethod]
        public async Task SuggestingTicksAsManyAsAskedFor()
        {
            var (vm, _) = await AssistentAsync();
            vm.Anzahl = 1;

            vm.Suggest();

            Assert.AreEqual(1, vm.Kategorien.Count(k => k.Gewaehlt));
            Assert.IsTrue(vm.CreateCommand.CanExecute(null));
        }

        [TestMethod]
        public async Task DuplicatingCreatesAGameWithTheSameQuestions()
        {
            var vm = new DuplicateGameViewModel(world.Game);
            StringAssert.EndsWith(vm.Name, "(Kopie)");

            await vm.CreateAsync();
            angelegt.Add(vm.Angelegt!.Id);

            var aufbau = new EditGameViewModel();
            await aufbau.LoadModel(vm.Angelegt.Id);
            Assert.IsTrue(aufbau.IsBuilding);
            Assert.AreEqual(world.Question.Id, aufbau.Zellen.Single(z => z.HatFrage).QuestionBaseId);
            Assert.IsFalse(aufbau.HasUnsavedChanges);
        }

        [TestMethod]
        public void TheGamesWindowOffersBothWays()
        {
            List<string> texte = [];

            UiTestHost.Run(() =>
            {
                var fenster = new GamesView();
                var inhalt = (FrameworkElement)fenster.Content;
                inhalt.Measure(new Size(900, 500));
                inhalt.Arrange(new Rect(0, 0, 900, 500));
                inhalt.UpdateLayout();
                texte = Baum.Alle<Button>(inhalt).Where(b => b.Command != null).Select(b => $"{b.Content}").ToList();
                fenster.Close();
            });

            CollectionAssert.IsSubsetOf(new[] { "Spiel zusammenstellen …", "Spiel duplizieren …" }, texte);
        }
    }
}
