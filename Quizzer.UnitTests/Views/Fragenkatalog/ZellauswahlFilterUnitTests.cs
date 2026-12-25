using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Views.HelperViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Quizzer.UnitTests.Views.Fragenkatalog
{
    /// <summary>Die Auswahl für eine Zelle: Kategorie der Spalte vorgewählt, und der Filter räumt keine Zelle leer.</summary>
    [TestClass]
    public class ZellauswahlFilterUnitTests
    {
        private TestGameBuilder world = null!;
        private DefaultQuestion frei = null!;

        [TestInitialize]
        public async Task SetUp()
        {
            UserPrompt.Current = new RecordingUserPrompt(answer: true);
            world = await TestGameBuilder.CreateAsync(QuestionType.Default, normalStepCount: 1);
            frei = new DefaultQuestion { Id = Guid.NewGuid(), Designation = "Freie " + Guid.NewGuid().ToString("N")[..6], CategoryId = world.Category.Id, Points = 100 };

            using var ctrl = new QuestionBasesController();
            await ctrl.InsertAsync(frei);
            await ctrl.SaveChangesAsync();
        }

        [TestCleanup]
        public async Task TearDown()
        {
            using (var ctrl = new QuestionBasesController())
            {
                await ctrl.DeleteAsync(frei.Id);
                await ctrl.SaveChangesAsync();
            }

            await world.DisposeAsync();
            UserPrompt.Reset();
        }

        private QuestionSelectorViewModel Auswahl(GameGridCoordinate zelle)
        {
            var vm = new QuestionSelectorViewModel();
            vm.SetDependencys(world.Game, zelle);
            return vm;
        }

        [TestMethod]
        public async Task TheCategoryOfTheColumnIsPreselectedOnce()
        {
            world.Game.Headers.Add(new Header { HeaderType = HeaderType.Column, Index = 7, Designation = world.Category.Designation.ToUpperInvariant() });
            var vm = Auswahl(new GameGridCoordinate { Id = Guid.NewGuid(), GameId = world.Game.Id, X = 7 });

            await vm.LoadForTestAsync();

            Assert.AreEqual(world.Category.Designation, vm.Filter.Kategorie!.Name);
            Assert.IsTrue(vm.AvailableQuestions.All(q => q.CategoryId == world.Category.Id));
            Assert.IsTrue(vm.AvailableQuestions.Any(q => q.Id == frei.Id));

            vm.Filter.ZuruecksetzenCommand.Execute(null);
            await vm.LoadForTestAsync();

            Assert.AreEqual("Alle Kategorien", vm.Filter.Kategorie!.Name, "Das Neuladen hat die Wahl des Spielleiters überschrieben.");
        }

        [TestMethod]
        public void HidingTheChosenRowKeepsTheCellOccupied()
        {
            var zelle = new GameGridCoordinate { Id = Guid.NewGuid(), GameId = world.Game.Id };
            var vm = Auswahl(zelle);
            vm.AllQuestion = [frei];
            vm.CalculateAvailableQuestions();

            UiTestHost.Run(() =>
            {
                var fenster = new QuestionSelectorView { DataContext = vm };
                var inhalt = (FrameworkElement)fenster.Content;
                inhalt.Measure(new Size(1100, 640));
                inhalt.Arrange(new Rect(0, 0, 1100, 640));
                inhalt.UpdateLayout();

                var raster = Finde<DataGrid>(inhalt)!;
                raster.SelectedItem = frei;
                Assert.AreEqual(frei.Id, zelle.QuestionBaseId, "Eine Markierung belegt die Zelle nicht mehr.");

                vm.Filter.Text = "gibt es nicht";
                inhalt.UpdateLayout();

                Assert.AreEqual(0, raster.Items.Count);
                Assert.AreEqual(frei.Id, zelle.QuestionBaseId, "Das Suchen hat die Frage von der Zelle genommen.");

                vm.Filter.Text = string.Empty;
                Assert.AreSame(frei, raster.SelectedItem, "Die gewählte Zeile ist nach dem Suchen nicht mehr markiert.");

                vm.DeselectCommand.Execute(null);
                Assert.IsNull(zelle.QuestionBaseId);

                fenster.Close();
            });
        }

        private static T? Finde<T>(DependencyObject wurzel) where T : DependencyObject
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(wurzel); i++)
            {
                var kind = VisualTreeHelper.GetChild(wurzel, i);

                if (kind as T is { } treffer || (treffer = Finde<T>(kind)) != null)
                    return treffer;
            }

            return null;
        }
    }
}
