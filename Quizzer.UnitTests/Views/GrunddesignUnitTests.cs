using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels;
using Quizzer.DataModels.Themes;
using Quizzer.Views.StaticRessources;
using System.IO;
using System.Windows.Media;

namespace Quizzer.UnitTests.Views
{
    /// <summary>
    /// Das mitgelieferte Design (M44) liegt wirklich neben dem Programm - gemessen am
    /// Ausgabeverzeichnis dieses Testlaufs, in das es über die Projektreferenz mitkommt.
    /// </summary>
    [TestClass]
    public class GrunddesignUnitTests
    {
        private string vorher = string.Empty;
        private string leer = string.Empty;

        [TestInitialize]
        public void SetUp()
        {
            vorher = Settings.FilePathQuizzer;

            // Ein leerer Datenordner: der frische Rechner, um den es geht.
            leer = Path.Combine(Path.GetTempPath(), "quizzer-grunddesign-" + Guid.NewGuid().ToString("N"));

            Directory.CreateDirectory(leer);

            Settings.FilePathQuizzer = leer;
        }

        [TestCleanup]
        public void TearDown()
        {
            Settings.FilePathQuizzer = vorher;

            Directory.Delete(leer, recursive: true);
        }

        /// <summary>
        /// Jede Textur, die ein Design kennt, wird mitgeliefert und lässt sich laden. Eine neue
        /// Zeile in <c>ThemeAssets.Texturen</c> ohne Datei unter <c>Quizzer/Grunddesign</c> fällt hier.
        /// </summary>
        [TestMethod]
        public void EveryTextureIsShippedAndLoads()
        {
            var rueckfall = Brushes.Red;

            UiTestHost.Run(() =>
            {
                foreach (var textur in ThemeAssets.Texturen)
                {
                    var pfad = ThemeAssets.Resolve(null, textur.Dateiname);

                    Assert.AreEqual(Path.Combine(Settings.GrunddesignRoot, textur.Dateiname), pfad,
                        $"{textur.Beschriftung} kommt bei leerem Datenordner nicht aus dem mitgelieferten Design.");

                    var pinsel = StaticResources.CreateImageBrushOrFallback(pfad, Stretch.Fill, rueckfall);

                    Assert.IsInstanceOfType<ImageBrush>(pinsel,
                        $"{textur.Beschriftung} ({pfad}) wird nicht mitgeliefert oder lässt sich nicht laden.");
                }
            });
        }

        /// <summary>
        /// M45: der Audio-Platzhalter ist keine Design-Textur, wird aber mitgeliefert - sonst
        /// stünde auf einem frischen Rechner bei jedem Audio-Schritt nichts.
        /// </summary>
        [TestMethod]
        public void TheAudioPlaceholderIsShippedAndLoads()
        {
            var pfad = Settings.AudioPlaceholderFile;

            Assert.AreEqual(Path.Combine(Settings.GrunddesignRoot, "AudioPlaceholderFile.png"), pfad,
                "Der Audio-Platzhalter kommt bei leerem Datenordner nicht aus dem mitgelieferten Design.");

            Brush pinsel = Brushes.Red;

            UiTestHost.Run(() => pinsel = StaticResources.CreateImageBrushOrFallback(pfad, Stretch.Fill, Brushes.Red));

            Assert.IsInstanceOfType<ImageBrush>(pinsel,
                $"Der Audio-Platzhalter ({pfad}) wird nicht mitgeliefert oder lässt sich nicht laden.");
        }
    }
}
