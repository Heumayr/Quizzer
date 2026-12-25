using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Themes;
using Quizzer.Views.GameViews.QuestionViews;
using Quizzer.Views.GameViews.QuestionViews.Typed;
using Quizzer.Views.StaticRessources;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>Die Platzhalter für Ton und Video gehören zum Design und lassen sich dort austauschen (M45).</summary>
    [TestClass]
    [DoNotParallelize]
    public class MedienPlatzhalterUnitTests
    {
        private const string Ordner = "Probe";

        private string vorher = string.Empty;
        private string leer = string.Empty;

        [TestInitialize]
        public void SetUp()
        {
            vorher = Settings.FilePathQuizzer;
            leer = Path.Combine(Path.GetTempPath(), "quizzer-platzhalter-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(leer, "Themes", Ordner));
            Settings.FilePathQuizzer = leer;
            ThemeBrushes.Forget();
        }

        [TestCleanup]
        public void TearDown()
        {
            Settings.FilePathQuizzer = vorher;
            ThemeBrushes.Forget();

            try
            {
                Directory.Delete(leer, recursive: true);
            }
            catch (IOException)
            {
                // Der Spieler gibt die Mediendatei erst verzoegert frei; ein liegengebliebener Temp-Ordner ist kein Fehlschlag.
            }
        }

        private void LegeBildAn(string datei, int kante)
        {
            var bild = BitmapSource.Create(kante, kante, 96, 96, System.Windows.Media.PixelFormats.Bgr24, null, new byte[kante * kante * 3], kante * 3);
            var kodierer = new PngBitmapEncoder();
            kodierer.Frames.Add(BitmapFrame.Create(bild));

            using var ziel = File.Create(Path.Combine(leer, "Themes", Ordner, datei));
            kodierer.Save(ziel);
        }

        /// <summary>Baut die Ansicht eines Medienschritts auf und nennt die Kantenlänge des gezeigten Platzhalters; 0 ohne Bild.</summary>
        private int GezeigteKante(ResourceType typ)
        {
            var name = Guid.NewGuid().ToString("N") + (typ == ResourceType.Video ? ".mp4" : ".mp3");
            File.WriteAllText(Path.Combine(leer, name), "x");

            var kontext = new QuestionStepViewContext();
            var ansicht = new ResourceViewerControl
            {
                RootFolder = leer,
                AudioPlaceholderFile = kontext.AudioPlaceholderFile,
                VideoPlaceholderFile = kontext.VideoPlaceholderFile,
                DataContext = new QuestionStepResource { ResourceTyp = typ, ResourceFileName = name },
            };

            var bild = (Image)ansicht.FindName("Platzhalter");
            var symbol = (UIElement)ansicht.FindName("MedienSymbol");

            Assert.AreNotEqual(bild.Visibility, symbol.Visibility, "Bild und gezeichnetes Zeichen schließen sich aus.");

            var kante = bild.Visibility == Visibility.Visible ? ((BitmapSource)bild.Source).PixelWidth : 0;

            // Das Medium wieder freigeben, sonst haelt der Spieler die Datei.
            ansicht.DataContext = null;

            return kante;
        }

        [TestMethod]
        [DataRow(ResourceType.Audio, ThemeAssets.AudioPlatzhalterDatei)]
        [DataRow(ResourceType.Video, ThemeAssets.VideoPlatzhalterDatei)]
        public void TheThemeDecidesWhichPictureStandsForSoundAndVideo(ResourceType typ, string datei)
        {
            UiTestHost.Run(() =>
            {
                LegeBildAn(datei, 11);

                Assert.IsTrue(GezeigteKante(typ) > 100, "Ohne Design steht das mitgelieferte Bild da.");

                ThemeBrushes.SetCurrent(new GameTheme { FolderName = Ordner });
                Assert.AreEqual(11, GezeigteKante(typ), "Das Design bringt ein eigenes Bild mit, gezeigt wird ein anderes.");
            });
        }

        /// <summary>Im Design-Fenster wird unter demselben Namen ersetzt - ein Zwischenspeicher am Pfad zeigte weiter das alte Bild.</summary>
        [TestMethod]
        public void AnExchangedPictureIsShownRightAway()
        {
            UiTestHost.Run(() =>
            {
                ThemeBrushes.SetCurrent(new GameTheme { FolderName = Ordner });

                LegeBildAn(ThemeAssets.AudioPlatzhalterDatei, 11);
                Assert.AreEqual(11, GezeigteKante(ResourceType.Audio));

                LegeBildAn(ThemeAssets.AudioPlatzhalterDatei, 23);
                Assert.AreEqual(23, GezeigteKante(ResourceType.Audio), "Nach dem Austausch steht noch das alte Bild da.");
            });
        }

        [TestMethod]
        public void AnUnreadablePictureFallsBackToTheDrawnSymbol()
        {
            UiTestHost.Run(() =>
            {
                ThemeBrushes.SetCurrent(new GameTheme { FolderName = Ordner });
                File.WriteAllText(Path.Combine(leer, "Themes", Ordner, ThemeAssets.VideoPlatzhalterDatei), "kein Bild");

                Assert.AreEqual(0, GezeigteKante(ResourceType.Video));
            });
        }
    }
}
