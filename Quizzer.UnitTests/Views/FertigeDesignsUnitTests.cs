using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Themes;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Views;
using Quizzer.Views.GameViews.Sub;
using Quizzer.Views.StaticRessources;
using System.IO;

namespace Quizzer.UnitTests.Views
{
    /// <summary>„Fertige Designs hinzufügen" - mit den wirklich mitgelieferten Bildern aus dem Ausgabeordner.</summary>
    [TestClass]
    public class FertigeDesignsUnitTests
    {
        private string vorher = null!;
        private string leer = null!;
        private RecordingUserPrompt prompt = null!;

        [TestInitialize]
        public async Task SetUp()
        {
            vorher = Settings.FilePathQuizzer;
            leer = Path.Combine(Path.GetTempPath(), "quizzer-fertige-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(leer);
            Settings.FilePathQuizzer = leer;
            ThemeBrushes.Forget();
            UserPrompt.Current = prompt = new RecordingUserPrompt(answer: true);
            await RaeumeAufAsync();
        }

        [TestCleanup]
        public async Task TearDown()
        {
            await RaeumeAufAsync();
            Settings.FilePathQuizzer = vorher;
            ThemeBrushes.Forget();
            Directory.Delete(leer, recursive: true);
        }

        private static async Task RaeumeAufAsync()
        {
            using var ctrl = new GameThemesController();
            var ordner = MitgelieferteDesigns.Alle.Select(v => v.Ordner).ToHashSet();

            foreach (var design in (await ctrl.GetAllAsync()).Where(d => ordner.Contains(d.FolderName)))
                await ctrl.DeleteAsync(design.Id);

            await ctrl.SaveChangesAsync();
        }

        [TestMethod]
        public async Task TheReadyMadeDesignsArriveCompleteAndOnlyOnce()
        {
            var vm = new GameThemesViewModel();
            var befehl = (AsyncRelayCommand)vm.AddShippedThemesCommand;

            await befehl.ExecuteAsync(null);
            await befehl.ExecuteAsync(null);

            Assert.AreEqual(1, prompt.Informations.Count, "Erst der zweite Druck meldet sich: es fehlt nichts mehr.");

            foreach (var vorlage in MitgelieferteDesigns.Alle)
            {
                var design = vm.Themes.Single(t => t.FolderName == vorlage.Ordner);
                Assert.AreEqual(vorlage.Schema, design.AnimationScheme);

                ThemeBrushes.SetCurrent(design);
                Assert.AreEqual(ThemeAssets.Resolve(design.FolderName, "PlaceholderPlayer.png"), new PlayerStatsContext { Player = new Player() }.PlayerImagePath,
                    $"{vorlage.Name}: die Spielerkarte zeigt ohne eigenes Bild den Platzhalter eines anderen Designs.");

                foreach (var textur in ThemeAssets.Texturen)
                {
                    Assert.IsTrue(ThemeAssets.IsOwn(design.FolderName, textur.Dateiname), $"{vorlage.Name}: {textur.Beschriftung} fehlt.");
                    Assert.IsNotNull(Bildlader.Lade(ThemeAssets.Resolve(design.FolderName, textur.Dateiname)), $"{vorlage.Name}: {textur.Beschriftung} lädt nicht.");
                }
            }
        }
    }
}
