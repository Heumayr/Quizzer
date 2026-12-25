using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.Logic.Demo;
using Quizzer.Views;

namespace Quizzer.UnitTests.Views
{
    /// <summary>Der Knopf „Demospiele anlegen …" in der Spieleliste (M63): erst fragen, dann beide Spiele anlegen und zeigen.</summary>
    [TestClass]
    public class DemospieleKnopfUnitTests
    {
        [TestInitialize]
        public void SetUp() => TestEnvironment.ClearDiscardedChanges();

        [TestCleanup]
        public async Task TearDown()
        {
            await DemoDataRemover.RemoveAsync();
            UserPrompt.Reset();
            TestEnvironment.ClearDiscardedChanges();
        }

        private static List<string> Demospiele(GamesViewModel vm)
            => vm.Games.Select(g => g.Designation).Where(d => d.StartsWith(DemoDataSeeder.Marke, StringComparison.Ordinal)).Order().ToList();

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task ThePressAsksFirstAndThenShowsBothGames(bool antwort)
        {
            var prompt = new RecordingUserPrompt(antwort);
            UserPrompt.Current = prompt;

            var vm = new GamesViewModel();
            await vm.LoadForTestAsync();

            await ((AsyncRelayCommand)vm.Demospiele.AnlegenCommand).ExecuteAsync(null);

            Assert.AreEqual(1, prompt.Confirmations.Count, "Der Knopf fragt nicht vorher.");

            string[] erwartet = antwort
                ? [$"{DemoDataSeeder.Marke} {DemoRundgang.Name} 1", $"{DemoDataSeeder.Marke} {DemoDataSeeder.TeamabendName} 1"]
                : [];

            CollectionAssert.AreEqual(erwartet, Demospiele(vm), string.Join(", ", Demospiele(vm)));
            Assert.AreEqual(antwort ? 1 : 0, prompt.Informations.Count, "Der Knopf sagt nicht, was geschah.");
        }
    }
}
