using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Themes;
using System.IO;

namespace Quizzer.LogicUnitTests.DataModels.Themes
{
    /// <summary>Die fertigen Designs: was fehlt noch, und was passiert mit einem Ordner, in dem schon Bilder liegen.</summary>
    [TestClass]
    [DoNotParallelize]
    public class MitgelieferteDesignsUnitTests
    {
        private string probe = null!;
        private string datenVorher = null!;
        private string designsVorher = null!;

        [TestInitialize]
        public void SetUp()
        {
            datenVorher = Settings.FilePathQuizzer;
            designsVorher = Settings.DesignsRoot;
            probe = Path.Combine(Path.GetTempPath(), "quizzer-fertige-" + Guid.NewGuid().ToString("N"));
            Settings.FilePathQuizzer = Path.Combine(probe, "Daten");
            Settings.DesignsRoot = Path.Combine(probe, "Designs");

            foreach (var vorlage in MitgelieferteDesigns.Alle)
            {
                var ordner = Path.Combine(Settings.DesignsRoot, vorlage.Ordner);
                Directory.CreateDirectory(ordner);

                foreach (var textur in ThemeAssets.Texturen)
                    File.WriteAllText(Path.Combine(ordner, textur.Dateiname), "mitgeliefert");
            }
        }

        [TestCleanup]
        public void TearDown()
        {
            Settings.FilePathQuizzer = datenVorher;
            Settings.DesignsRoot = designsVorher;
            Directory.Delete(probe, recursive: true);
        }

        [TestMethod]
        public void CopyingBringsEveryTextureButKeepsWhatIsAlreadyThere()
        {
            var vorlage = MitgelieferteDesigns.Alle[0];
            var eigenes = Path.Combine(ThemeAssets.FolderOf(vorlage.Ordner), "Background.png");
            Directory.CreateDirectory(Path.GetDirectoryName(eigenes)!);
            File.WriteAllText(eigenes, "eigenes Bild");

            MitgelieferteDesigns.KopiereTexturen(vorlage);

            foreach (var textur in ThemeAssets.Texturen)
                Assert.IsTrue(ThemeAssets.IsOwn(vorlage.Ordner, textur.Dateiname), $"{textur.Beschriftung} fehlt nach dem Kopieren.");

            Assert.AreEqual("eigenes Bild", File.ReadAllText(eigenes), "Ein eigenes Bild wurde überschrieben.");
        }

        /// <summary>
        /// Ein Design, das vor einem neuen Bild hinzugefügt wurde, hat es nicht im Ordner. Dann gilt das Bild seiner Vorlage,
        /// nicht das des Grunddesigns - und ein eigenes schlägt beide.
        /// </summary>
        [TestMethod]
        public void ADesignAddedEarlierGetsLaterPicturesFromItsTemplate()
        {
            var ordner = MitgelieferteDesigns.Alle[0].Ordner;
            var datei = ThemeAssets.AudioPlatzhalterDatei;

            Assert.AreEqual(Path.Combine(Settings.DesignsRoot, ordner, datei), ThemeAssets.Resolve(ordner, datei));
            Assert.IsFalse(ThemeAssets.IsOwn(ordner, datei), "Das Bild der Vorlage ist kein eigenes.");
            Assert.IsNull(ThemeAssets.BeimDesign("Anderes", datei), "Ein fremdes Design bekommt die Vorlage nicht.");

            var eigenes = Path.Combine(ThemeAssets.FolderOf(ordner), datei);
            Directory.CreateDirectory(Path.GetDirectoryName(eigenes)!);
            File.WriteAllText(eigenes, "eigenes Bild");

            Assert.AreEqual(eigenes, ThemeAssets.Resolve(ordner, datei));
        }

        [TestMethod]
        public void ARenamedDesignIsStillRecognizedByItsFolder()
        {
            var vorlage = MitgelieferteDesigns.Alle[0];
            var umbenannt = new GameTheme { Designation = "Mein Abend", FolderName = vorlage.Ordner.ToUpperInvariant() };

            CollectionAssert.AreEqual(MitgelieferteDesigns.Alle.Skip(1).ToList(), MitgelieferteDesigns.Fehlende([umbenannt]).ToList());
        }
    }
}
