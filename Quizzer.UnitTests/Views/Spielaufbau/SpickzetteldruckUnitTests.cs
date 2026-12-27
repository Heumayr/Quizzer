using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Views;
using Quizzer.Views.HelperViewModels;
using Quizzer.Views.Spielaufbau;
using System.ComponentModel;
using System.IO;

namespace Quizzer.UnitTests.Views.Spielaufbau
{
    /// <summary>M82: „Spickzettel drucken" im Spielaufbau schreibt die Seite und öffnet sie im Browser.</summary>
    [TestClass]
    public class SpickzetteldruckUnitTests
    {
        private readonly string vorgabe = Spickzetteldruck.Datei;
        private readonly string ordner = Path.Combine(Path.GetTempPath(), $"quizzer-spickzettel-{Guid.NewGuid():N}");
        private readonly List<Uri> geoeffnet = [];
        private RecordingUserPrompt prompt = null!;
        private TestGameBuilder world = null!;

        [TestInitialize]
        public async Task SetUp()
        {
            UserPrompt.Current = prompt = new RecordingUserPrompt();
            Spickzetteldruck.Datei = Path.Combine(ordner, "Spickzettel.html");
            Spickzetteldruck.Starte = geoeffnet.Add;
            world = await TestGameBuilder.CreateAsync(QuestionType.Default, normalStepCount: 1);
        }

        [TestCleanup]
        public async Task TearDown()
        {
            Spickzetteldruck.Datei = vorgabe;
            Spickzetteldruck.Starte = Quellenoeffner.StarteBrowser;
            await world.DisposeAsync();
            UserPrompt.Reset();

            if (Directory.Exists(ordner))
                Directory.Delete(ordner, recursive: true);
        }

        private async Task DruckeAsync()
        {
            var vm = new EditGameViewModel();
            await vm.LoadModel(world.Game.Id);
            await ((AsyncRelayCommand)vm.Spickzettel.DruckeCommand).ExecuteAsync(null);
        }

        [TestMethod]
        public async Task ThePageCarriesQuestionHintAndSolution()
        {
            await DruckeAsync();

            Assert.AreEqual(new Uri(Spickzetteldruck.Datei), geoeffnet.Single());
            var seite = await File.ReadAllTextAsync(Spickzetteldruck.Datei);
            foreach (var text in new[] { world.Game.Designation, "Wie hoch ist der Grossglockner?", "Hinweis 1", "3798 Meter" })
                StringAssert.Contains(seite, text);
        }

        [TestMethod]
        public async Task WithoutQuestionsNothingOpens()
        {
            using (var cells = new GameGridCoordinatesController())
            {
                await cells.DeleteAsync(world.Coordinate.Id);
                await cells.SaveChangesAsync();
            }

            await DruckeAsync();

            Assert.AreEqual(0, geoeffnet.Count);
            StringAssert.Contains(prompt.Informations.Single(), "keine Fragen");
        }

        [TestMethod]
        public async Task ABrowserThatWillNotStartIsReportedWithThePath()
        {
            Spickzetteldruck.Starte = _ => throw new Win32Exception("kein Browser");

            await DruckeAsync();

            StringAssert.Contains(prompt.Informations.Single(), Spickzetteldruck.Datei);
        }
    }
}
