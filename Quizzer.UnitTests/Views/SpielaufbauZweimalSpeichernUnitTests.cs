using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Views;

namespace Quizzer.UnitTests.Views
{
    /// <summary>
    /// Im Spielaufbau mehrmals speichern, ohne das Fenster zu schließen: Köpfe und Zellen brauchen nach jedem Speichern ihre
    /// neue RowVersion, sonst hält das nächste die eigene Änderung für eine fremde (<c>DbUpdateConcurrencyException</c>).
    /// </summary>
    [TestClass]
    public class SpielaufbauZweimalSpeichernUnitTests
    {
        private TestGameBuilder world = null!;
        private EditGameViewModel vm = null!;

        [TestInitialize]
        public async Task SetUp()
        {
            UserPrompt.Current = new RecordingUserPrompt(answer: true);
            world = await TestGameBuilder.CreateAsync(QuestionType.Default, normalStepCount: 1);
            vm = new EditGameViewModel();
            await vm.LoadModel(world.Game.Id);
        }

        [TestCleanup]
        public async Task TearDown()
        {
            await world.DisposeAsync();
            UserPrompt.Reset();
        }

        [TestMethod]
        public async Task TheSameCellCanBeSavedAgainAndAgain()
        {
            var punkte = new List<int>();

            for (var faktor = 2; faktor <= 4; faktor++)
            {
                vm.Punkte.PhaseMultiplier = faktor;
                await vm.VMSaveAsync();
                punkte.Add((await GespeichertAsync()).GameGridCoordinates.Single(c => c.HatFrage).CurrentPoints);
            }

            Assert.HasCount(3, punkte.Distinct().ToList(), "Nicht jedes Speichern hat die Punkte geändert: " + string.Join(", ", punkte));
        }

        [TestMethod]
        public async Task TheSameHeaderCanBeRenamedAgainAndAgain()
        {
            foreach (var name in new[] { "Musik", "Geschichte", "Sport" })
            {
                vm.Raster.GameGridVMs.ColumnHeaderVMs[0].Text = name;
                await vm.VMSaveAsync();

                Assert.AreEqual(name, (await GespeichertAsync()).Columns.Single(h => h.Index == 1).Designation);
            }
        }

        private async Task<Game> GespeichertAsync()
        {
            using var ctrl = new GamesController();
            return (await ctrl.GetAsync(world.Game.Id))!;
        }
    }
}
