using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Helpers;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Views.GameViews;
using System.Windows;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>M82: „Wer spielt mit?" sagt, welche Fragen jemand schon kennt, und tauscht sie auf Wunsch aus.</summary>
    [TestClass]
    public class BekannteFragenUnitTests
    {
        private RecordingUserPrompt prompt = null!;
        private TestGameBuilder world = null!;
        private Game frueher = null!;

        /// <summary>Das Spiel des Abends; in einem früheren hat der erste Mitspieler dieselbe Frage schon gehabt.</summary>
        [TestInitialize]
        public async Task SetUp()
        {
            UserPrompt.Current = prompt = new RecordingUserPrompt(answer: true);
            TestEnvironment.ClearSwallowedExceptions();
            world = await TestGameBuilder.CreateAsync(playerCount: 2);

            frueher = new Game { Id = Guid.NewGuid(), Designation = "Früher" };
            using var games = new GamesController();
            using var cells = new GameGridCoordinatesController(games);
            using var seats = new PlayerXGamesController(games);
            await games.InsertAsync(frueher);
            await cells.InsertAsync(new GameGridCoordinate { Id = Guid.NewGuid(), GameId = frueher.Id, QuestionBaseId = world.Question.Id, IsDone = true });
            await seats.InsertAsync(new PlayerXGame { Id = Guid.NewGuid(), GameId = frueher.Id, PlayerId = world.Players[0].Id });
            await games.SaveChangesAsync();
        }

        [TestCleanup]
        public async Task TearDown()
        {
            using (var games = new GamesController())
            {
                await games.DeleteAsync(frueher.Id);
                await games.SaveChangesAsync();
            }

            await world.DisposeAsync();
            UserPrompt.Reset();
        }

        private async Task<GamePlayersViewModel> OeffneAsync()
        {
            var vm = new GamePlayersViewModel { GameId = world.Game.Id };
            await vm.LoadForTestAsync();
            return vm;
        }

        private async Task<Guid> NeueFrageAsync()
        {
            var frage = Factory.CreateNewQuestion(QuestionType.Default);
            (frage.Id, frage.CategoryId, frage.Designation, frage.DesignationShort, frage.Points) = (Guid.NewGuid(), world.Category.Id, "Ersatz", "E", 200);
            using var questions = new QuestionBasesController();
            await questions.UpsertAsync(frage); // geht mit der Kategorie wieder weg (CASCADE)
            await questions.SaveChangesAsync();
            return frage.Id;
        }

        private async Task<Guid?> FrageInDerDatenbankAsync()
        {
            using var games = new GamesController();
            return (await games.GetAsync(world.Game.Id))!.SpielbareZellen.Single().QuestionBaseId;
        }

        [TestMethod]
        public async Task TheHintFollowsTheTicks()
        {
            var vm = await OeffneAsync();
            var kennt = vm.Choices.Single(c => c.Player.Id == world.Players[0].Id);

            Assert.AreEqual(Visibility.Visible, vm.Bekannt.Sichtbarkeit);
            StringAssert.Contains(vm.Bekannt.Zeilen.Single(), kennt.Name);
            Assert.IsFalse(vm.Bekannt.Zeilen.Single().Contains(world.Players[1].DisplayName), "Der zweite kennt die Frage nicht.");
            Assert.IsFalse(vm.Bekannt.Zeilen.Single().Contains(world.Question.QuestionText), "Der Hinweis verrät die Frage.");

            var gemeldet = new List<string?>();
            vm.Bekannt.PropertyChanged += (_, e) => gemeldet.Add(e.PropertyName);
            kennt.IsChecked = false;

            Assert.AreEqual(Visibility.Collapsed, vm.Bekannt.Sichtbarkeit);
            CollectionAssert.Contains(gemeldet, nameof(vm.Bekannt.Sichtbarkeit));
            Assert.IsFalse(vm.Bekannt.TauscheCommand.CanExecute(null));
            TestEnvironment.ThrowIfAnythingWasSwallowed();
        }

        [TestMethod]
        public async Task ExchangingBringsAQuestionNobodyKnows()
        {
            var ersatz = await NeueFrageAsync();
            var vm = await OeffneAsync();

            await ((AsyncRelayCommand)vm.Bekannt.TauscheCommand).ExecuteAsync(null);

            Assert.AreEqual(1, prompt.Confirms.Count);
            Assert.AreEqual(ersatz, await FrageInDerDatenbankAsync());
            Assert.AreEqual(Visibility.Collapsed, vm.Bekannt.Sichtbarkeit, "Nach dem Austausch kennt niemand mehr eine Frage.");
            TestEnvironment.ThrowIfAnythingWasSwallowed();
        }

        [TestMethod]
        public async Task ANoChangesNothing()
        {
            await NeueFrageAsync();
            UserPrompt.Current = new RecordingUserPrompt(answer: false);
            var vm = await OeffneAsync();

            await ((AsyncRelayCommand)vm.Bekannt.TauscheCommand).ExecuteAsync(null);

            Assert.AreEqual(world.Question.Id, await FrageInDerDatenbankAsync());
            Assert.AreEqual(Visibility.Visible, vm.Bekannt.Sichtbarkeit);
        }

        [TestMethod]
        public async Task WithoutAFreeQuestionItSaysSo()
        {
            var vm = await OeffneAsync();

            await ((AsyncRelayCommand)vm.Bekannt.TauscheCommand).ExecuteAsync(null);

            Assert.AreEqual(0, prompt.Confirms.Count);
            StringAssert.Contains(prompt.Informations.Single(), "allen neu");
        }
    }
}
