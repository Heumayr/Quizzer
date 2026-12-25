using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Spielaufbau;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Views;
using Quizzer.Views.HelperViewModels;
using System.Windows;
using System.Windows.Controls;

namespace Quizzer.UnitTests.Views.Spielaufbau
{
    /// <summary>Maus, Prüfliste und Füllen im Spielaufbau (M51, Nummern 3, 4, 5): was am Schirm steht, steht auch in der Datenbank.</summary>
    [TestClass]
    public class SpielfeldImAufbauUnitTests
    {
        private RecordingUserPrompt prompt = null!;
        private TestGameBuilder world = null!;
        private EditGameViewModel vm = null!;

        [TestInitialize]
        public async Task SetUp()
        {
            UserPrompt.Current = prompt = new RecordingUserPrompt(answer: true);
            world = await TestGameBuilder.CreateAsync(QuestionType.Default);
            vm = new EditGameViewModel();
            await vm.LoadModel(world.Game.Id);
        }

        [TestCleanup]
        public async Task TearDown()
        {
            await world.DisposeAsync();
            UserPrompt.Reset();
        }

        private GameGridCoordinate Zelle(int x, int y) => vm.Zellen.Single(z => z.X == x && z.Y == y);

        private async Task<(int X, int Y, int Punkte)[]> InDerDatenbankAsync()
        {
            using var ctrl = new GameGridCoordinatesController();
            return (await ctrl.GetAllAsync()).Where(z => z.GameId == world.Game.Id && z.HatFrage).Select(z => (z.X, z.Y, z.CurrentPoints)).ToArray();
        }

        [TestMethod]
        public async Task AMovedQuestionIsStoredAtOnceAndLeavesNoCopy()
        {
            var punkte = Zelle(0, 0).CurrentPoints;
            Assert.IsTrue(punkte > 0);

            await vm.Feld.MoveAsync(Zelle(0, 0), Zelle(2, 3));

            CollectionAssert.AreEqual(new[] { (2, 3, punkte) }, await InDerDatenbankAsync());
            Assert.IsFalse(vm.HasUnsavedChanges, "Der Zug ist gespeichert - danach darf niemand nach Ungespeichertem fragen.");

            // Zurueck: die zweite Sicherung derselben Zellen darf nicht an der RowVersion scheitern.
            await vm.Feld.MoveAsync(Zelle(2, 3), Zelle(0, 0));
            CollectionAssert.AreEqual(new[] { (0, 0, punkte) }, await InDerDatenbankAsync());
        }

        [TestMethod]
        public async Task PlayedCellsStayAndSayWhy()
        {
            Zelle(0, 0).IsDone = true;

            await vm.Feld.MoveAsync(Zelle(0, 0), Zelle(1, 0));
            await vm.Feld.ClearAsync(Zelle(0, 0));

            Assert.AreEqual(2, prompt.Informs.Count);
            Assert.AreEqual((0, 0), (await InDerDatenbankAsync()).Select(z => (z.X, z.Y)).Single());
        }

        [TestMethod]
        public async Task NothingMovesOnceTheGameRuns()
        {
            using (var ctrl = new GamesController())
            {
                var spiel = (await ctrl.GetAsync(world.Game.Id))!;
                spiel.State = GameState.InProgress;
                await ctrl.UpdateAsync(spiel);
                await ctrl.SaveChangesAsync();
            }

            await vm.LoadModel(world.Game.Id);
            await vm.Feld.MoveAsync(Zelle(0, 0), Zelle(1, 0));

            Assert.IsTrue(Zelle(0, 0).HatFrage && !Zelle(1, 0).HatFrage);
        }

        [TestMethod]
        public async Task ClearingAsksAndANoKeepsTheQuestion()
        {
            UserPrompt.Current = prompt = new RecordingUserPrompt(answer: false);
            await vm.Feld.ClearAsync(Zelle(0, 0));
            Assert.AreEqual(1, (await InDerDatenbankAsync()).Length);

            UserPrompt.Current = prompt = new RecordingUserPrompt(answer: true);
            await vm.Feld.ClearAsync(Zelle(0, 0));
            Assert.AreEqual(0, (await InDerDatenbankAsync()).Length);

            using var ctrl = new QuestionBasesController();
            Assert.IsNotNull(await ctrl.GetAsync(world.Question.Id), "Mit der Zelle ist die Frage selbst verschwunden.");
        }

        /// <summary>Die Kacheln sind verdrahtet: Ablegen löst denselben Zug aus, und jede kennt beide Befehle.</summary>
        [TestMethod]
        public async Task DroppingATileOnAnotherRunsTheMove()
        {
            var kacheln = 0;

            UiTestHost.Run(() =>
            {
                var fenster = new EditGameView { DataContext = vm };
                var inhalt = (FrameworkElement)fenster.Content;
                inhalt.Measure(new Size(1600, 900));
                inhalt.Arrange(new Rect(0, 0, 1600, 900));
                inhalt.UpdateLayout();

                var alle = Baum.Alle<UcCellView>(inhalt).ToList();
                kacheln = alle.Count(k => k is { Command: not null, MoveCommand: not null, ClearCommand: not null, AllowDrop: true, Focusable: true });

                UcCellView Kachel(int x, int y) => alle.Single(k => k.CommandParameter is ViewModels.GameGridCoordinateViewModel z && z.X == x && z.Y == y);
                Kachel(3, 1).DropFrom(Kachel(0, 0));
            });

            Assert.AreEqual(25, kacheln);

            for (var i = 0; i < 50 && !(await InDerDatenbankAsync()).Any(z => z is { X: 3, Y: 1 }); i++)
                await Task.Delay(100);

            Assert.AreEqual((3, 1), (await InDerDatenbankAsync()).Select(z => (z.X, z.Y)).Single());
        }

        // ---- Prüfliste ----

        [TestMethod]
        public async Task TheChecklistFollowsMovesAndHeaders()
        {
            bool Nennt(string text) => vm.Pruefliste.Befunde.Any(b => b.Text.Contains(text));

            Assert.IsTrue(Nennt("Spalte 1: Zeilen 2, 3, 4, 5 leer"), string.Join(" | ", vm.Pruefliste.Befunde.Select(b => b.Text)));

            vm.Raster.GameGridVMs.ColumnHeaderVMs[0].Text = "Berge";
            Assert.IsTrue(Nennt("„Berge“: Zeilen 2, 3, 4, 5 leer"), "Die neue Ueberschrift kommt in der Pruefliste nicht an.");

            await vm.Feld.MoveAsync(Zelle(0, 0), Zelle(1, 0));
            Assert.IsTrue(Nennt("„Berge“: die ganze Spalte ist leer"), "Der Zug kommt in der Pruefliste nicht an.");
            StringAssert.StartsWith(vm.Pruefliste.Zusammenfassung, "Prüfliste: ");
        }

        [TestMethod]
        public async Task ABrokenQuestionShowsUpBeforeTheEvening()
        {
            using (var ctrl = new QuestionBasesController())
            {
                var frage = (await ctrl.GetAsync(world.Question.Id))!;
                frage.Points = -5;
                await ctrl.UpsertAsync(frage);
                await ctrl.SaveChangesAsync();
            }

            await vm.LoadModel(world.Game.Id);

            var befund = vm.Pruefliste.Befunde[0];
            Assert.AreEqual(Befundstufe.Fehler, befund.Stufe, befund.Text);
            Assert.AreSame(Zelle(0, 0), befund.Zelle);
        }

        // ---- Füllen ----

        [TestMethod]
        public async Task FillingUsesTheCategoryOfTheColumnItself()
        {
            using (var ctrl = new QuestionBasesController())
            {
                await ctrl.InsertAsync(new DataModels.Models.QuestionTypes.DefaultQuestion
                {
                    Id = Guid.NewGuid(), Designation = "Zweite", DesignationShort = "Z", CategoryId = world.Category.Id, Points = 100,
                });
                await ctrl.SaveChangesAsync();
            }

            await vm.Feld.ClearAsync(Zelle(0, 0));
            vm.Raster.GameGridVMs.ColumnHeaderVMs[2].Text = world.Category.Designation;

            await ((AsyncRelayCommand)vm.Fueller.FillEmptyCellsCommand).ExecuteAsync(null);

            var belegt = await InDerDatenbankAsync();
            Assert.AreEqual(2, belegt.Count(z => z is { X: 2, Punkte: > 0 }), "Die Spalte mit der Ueberschrift der Kategorie: " + string.Join(", ", belegt));
            Assert.AreEqual(2, belegt.Length, "Eine andere Spalte hat Fragen dieser Kategorie bekommen.");
        }
    }
}
