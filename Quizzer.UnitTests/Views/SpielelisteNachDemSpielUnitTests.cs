using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.Logic.Context;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Views;

namespace Quizzer.UnitTests.Views
{
    /// <summary>Nach dem Schliessen des Spielfensters zeigt die Spieleliste den neuen Stand, nicht den vom Oeffnen der Liste (M82).</summary>
    [TestClass]
    public class SpielelisteNachDemSpielUnitTests
    {
        private TestGameBuilder? world;

        [TestInitialize]
        public void SetUp() => TestEnvironment.ClearSwallowedExceptions();

        [TestCleanup]
        public async Task TearDown()
        {
            if (world != null)
                await world.DisposeAsync();
        }

        [TestMethod]
        public async Task TheListShowsWhatWasPlayedMeanwhile()
        {
            world = await TestGameBuilder.CreateAsync(playerCount: 2);
            var vm = new GamesViewModel();
            await vm.ZurueckZurListeAsync();
            Assert.AreEqual("in Vorbereitung", Stand(vm));
            vm.SelectedGames.Add(vm.Games.Single(g => g.Id == world.Game.Id));

            await using (var context = new DataContext())
            {
                context.Games.Single(g => g.Id == world.Game.Id).State = GameState.InProgress;
                context.GameGridCoordinates.Single(z => z.Id == world.Coordinate.Id).IsDone = true;
                await context.SaveChangesAsync();
            }

            await vm.ZurueckZurListeAsync();

            StringAssert.StartsWith(Stand(vm), "läuft, 1 von ");
            Assert.AreEqual(world.Game.Id, vm.SelectedGames.Single().Id, "Die Auswahl ging beim Auffrischen verloren.");
            TestEnvironment.ThrowIfAnythingWasSwallowed();
        }

        private string Stand(GamesViewModel vm)
        {
            var spiel = vm.Games.Single(g => g.Id == world!.Game.Id);
            return spiel.StandText;
        }
    }
}
