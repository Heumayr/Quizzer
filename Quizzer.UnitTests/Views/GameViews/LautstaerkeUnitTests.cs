using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.Views.GameViews.QuestionViews.Typed;
using Quizzer.Views.GameViews.QuestionViews.Typed.Media;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>Ein Regler für Ton und Video aus den Fragen, überall derselbe Wert (M82).</summary>
    [TestClass]
    [DoNotParallelize]
    public class LautstaerkeUnitTests
    {
        private string ablage = string.Empty;

        [TestInitialize]
        public void SetUp()
        {
            ablage = Path.Combine(Path.GetTempPath(), "quizzer-laut-" + Guid.NewGuid().ToString("N"));
            UserSettings.UseFolderForTests(ablage);
        }

        [TestCleanup]
        public void TearDown()
        {
            Lautstaerke.Aktuell.Prozent = 50;

            // Der verzoegerte Schreiber soll noch in den Wegwerfordner treffen.
            Thread.Sleep(Lautstaerke.Ruhe + TimeSpan.FromMilliseconds(200));
            UserSettings.UseFolderForTests(null);

            try
            {
                if (Directory.Exists(ablage))
                    Directory.Delete(ablage, recursive: true);
            }
            catch (IOException)
            {
                // Der Spieler gibt die Mediendatei erst verzoegert frei.
            }
        }

        private ResourceViewerControl Ansicht(bool spielleiter)
        {
            Directory.CreateDirectory(ablage);

            // Nur beim ersten Mal: danach hat die vorige Ansicht die Datei womöglich schon offen.
            if (Path.Combine(ablage, "lied.mp3") is var lied && !File.Exists(lied))
                File.WriteAllText(lied, "x");

            var ansicht = new ResourceViewerControl
            {
                RootFolder = ablage,
                IsMasterView = spielleiter,
                DataContext = new QuestionStepResource { ResourceTyp = ResourceType.Audio, ResourceFileName = "lied.mp3" },
            };

            ansicht.Measure(new Size(900, 600));
            ansicht.Arrange(new Rect(0, 0, 900, 600));
            ansicht.UpdateLayout();
            return ansicht;
        }

        private static double Laut(ResourceViewerControl ansicht) => ((MediaElement)ansicht.FindName("MediaPlayer")).Volume;

        private static Slider Regler(DependencyObject wurzel) => Nachfahren(wurzel).OfType<Slider>().Single();

        private static IEnumerable<DependencyObject> Nachfahren(DependencyObject wurzel)
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(wurzel); i++)
            {
                var kind = VisualTreeHelper.GetChild(wurzel, i);
                yield return kind;

                foreach (var enkel in Nachfahren(kind))
                    yield return enkel;
            }
        }

        [TestMethod]
        public void TheSliderSetsEveryPlayerAtOnce()
        {
            UiTestHost.Run(() =>
            {
                var eine = Ansicht(spielleiter: true);
                var andere = Ansicht(spielleiter: true);
                Assert.AreEqual(0.5, Laut(eine), 0.001, "Ohne Eingriff ist es so laut wie vor dem Regler.");

                var regler = Regler(eine);
                regler.Value = 20;

                Assert.AreEqual(0.2, Laut(eine), 0.001);
                Assert.AreEqual(0.2, Laut(andere), 0.001, "Die nächste Frage spielt wieder in der alten Lautstärke.");
                Assert.AreEqual(20d, Regler(andere).Value);
            });
        }

        /// <summary>Gezogen wird in vielen kleinen Schritten; gemerkt wird der letzte.</summary>
        [TestMethod]
        public void TheLastValueIsRememberedForTheNextStart()
        {
            var laut = new Lautstaerke();

            for (var wert = 49; wert >= 30; wert--)
                laut.Prozent = wert;

            Assert.IsFalse(UserSettings.Exists(), "Jeder Zwischenschritt schreibt die Einstellungsdatei.");

            Assert.IsTrue(SpinWait.SpinUntil(UserSettings.Exists, TimeSpan.FromSeconds(10)), "Der Wert wurde nie gemerkt.");
            Assert.AreEqual(30, new Lautstaerke().Prozent);
        }

        [TestMethod]
        public void OnlyTheGameMasterSeesTheSlider()
        {
            UiTestHost.Run(() =>
            {
                Assert.IsFalse(Sichtbar(Ansicht(spielleiter: false)), "Am Beamer steht ein Regler.");
                Assert.IsTrue(Sichtbar(Ansicht(spielleiter: true)));
            });

            static bool Sichtbar(ResourceViewerControl ansicht)
                => ((UIElement)ansicht.FindName("MediaControls")).Visibility == Visibility.Visible;
        }

        [TestMethod]
        public void AValueBeyondTheScaleIsCut()
        {
            var laut = new Lautstaerke { Prozent = 300 };
            Assert.AreEqual(1d, laut.Anteil);

            laut.Prozent = -5;
            Assert.AreEqual(0d, laut.Anteil);
        }
    }
}
