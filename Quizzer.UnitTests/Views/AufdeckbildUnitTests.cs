using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.Views.GameViews.QuestionViews.Typed;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Quizzer.UnitTests.Views
{
    /// <summary>Was die Aufdeckfrage mit dem Bild rechnet (M78): verkleinern, weichzeichnen, färben, und wohin ein Klick zeigt.</summary>
    [TestClass]
    public class AufdeckbildUnitTests
    {
        /// <summary>Links schwarz, rechts weiß.</summary>
        private static BitmapSource Halb(int breite, int hoehe)
        {
            var punkte = new byte[breite * hoehe * 4];

            for (var i = 0; i < breite * hoehe; i++)
            {
                var wert = (byte)(i % breite < breite / 2 ? 0 : 255);
                punkte[i * 4] = punkte[i * 4 + 1] = punkte[i * 4 + 2] = wert;
                punkte[i * 4 + 3] = 255;
            }

            var bild = BitmapSource.Create(breite, hoehe, 96, 96, PixelFormats.Pbgra32, null, punkte, breite * 4);
            bild.Freeze();

            return bild;
        }

        private static byte[] Zeile(BitmapSource bild)
        {
            var punkte = new byte[bild.PixelWidth * 4];
            bild.CopyPixels(new Int32Rect(0, bild.PixelHeight / 2, bild.PixelWidth, 1), punkte, punkte.Length, 0);

            return [.. Enumerable.Range(0, bild.PixelWidth).Select(i => punkte[i * 4])];
        }

        [TestMethod]
        public void ShrinkingAveragesInsteadOfPicking()
        {
            CollectionAssert.AreEqual(new byte[] { 0, 127, 255 }, Zeile(Bildfilter.Verkleinert(Halb(300, 90), 3)));
        }

        /// <summary>Doppelter Radius, doppelt breiter Übergang - auch weit über den 100 Punkten, bei denen <c>BlurEffect</c> stehen bleibt.</summary>
        [TestMethod]
        public void TheBlurGrowsWithItsRadius()
        {
            static double Uebergang(double radius)
            {
                var zeile = Zeile(Bildfilter.Weich(Halb(1600, 400), radius));

                return zeile.Count(w => w is > 25 and < 230) / (double)zeile.Length;
            }

            var schmal = Uebergang(0.1);

            Assert.IsTrue(schmal > 0.02, $"Kein Übergang: {schmal}");
            Assert.AreEqual(2, Uebergang(0.2) / schmal, 0.35);
        }

        [TestMethod]
        public void InvertingSwapsBlackAndWhite()
        {
            var zeile = Zeile(Bildfilter.Faerbe(Halb(10, 4), RevealTint.Inverted));

            Assert.AreEqual(255, zeile[0]);
            Assert.AreEqual(0, zeile[^1]);
        }

        /// <summary>Im vergrößerten Ausschnitt meint ein Klick die Stelle, die dort zu sehen ist - nicht die gleiche Stelle des ganzen Bildes.</summary>
        [TestMethod]
        public void AClickInsideTheZoomMeansWhatIsShownThere()
        {
            UiTestHost.Run(() =>
            {
                var bild = new Aufdeckbild();
                bild.Measure(new Size(800, 400));
                bild.Arrange(new Rect(0, 0, 800, 400));
                bild.Quelle = Halb(400, 400);

                // Das quadratische Bild liegt mittig: 200 Punkte Rand links und rechts.
                bild.Zeige(new() { Mode = RevealMode.Zoom, Staerke = 40, Optionen = new() { ZoomFactor = 4 }, Anteil = 1 });
                Assert.AreEqual((0.375, 0.375), bild.StelleBei(new Point(200, 0)));
                Assert.AreEqual((0.5, 0.5), bild.StelleBei(new Point(400, 200)));
                Assert.IsNull(bild.StelleBei(new Point(100, 200)), "Neben dem Bild liegt nichts.");

                bild.Zeige(new() { Mode = RevealMode.Zoom, Staerke = 40, Optionen = new() { ZoomFactor = 4 }, Aufgeloest = true });
                Assert.AreEqual((0, 0), bild.StelleBei(new Point(200, 0)));
            });
        }
    }
}
