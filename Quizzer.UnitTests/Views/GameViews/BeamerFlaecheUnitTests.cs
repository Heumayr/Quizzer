using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base.Beamer;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>Bühne, Text und Medienpanel der Frageanzeige: was hineinpasst, bleibt groß, und nichts wird abgeschnitten.</summary>
    [TestClass]
    public class BeamerFlaecheUnitTests
    {
        /// <summary>Laesst Auslegen, Laden und Entladen zu Ende laufen.</summary>
        private static void Pump() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);

        private static readonly string Lang = string.Join(" ", Enumerable.Repeat("Donaudampfschifffahrt", 60));

        private static T Lege<T>(T element, double breite, double hoehe) where T : UIElement
        {
            element.Measure(new Size(breite, hoehe));
            element.Arrange(new Rect(0, 0, breite, hoehe));
            element.UpdateLayout();
            return element;
        }

        [TestMethod]
        [DataRow(1920, 1080, 1600, 900)]
        [DataRow(960, 540, 1600, 900)]
        [DataRow(3440, 1440, 2150, 900)]
        [DataRow(600, 900, 1200, 1800)]
        public void TheStageAlwaysLaysOutAtTheSameLogicalHeight(double breite, double hoehe, double innenBreite, double innenHoehe)
            => UiTestHost.Run(() =>
            {
                var inhalt = new Grid();

                Lege(new Buehne { Child = inhalt }, breite, hoehe);

                Assert.AreEqual(innenBreite, inhalt.ActualWidth, 0.5);
                Assert.AreEqual(innenHoehe, inhalt.ActualHeight, 0.5);
            });

        [TestMethod]
        public void ShortTextStaysAtTheMaximumAndLongTextShrinksUntilItFits()
            => UiTestHost.Run(() =>
            {
                var kurz = Lege(new PassText { Text = "Wien", MaxSchrift = 80 }, 1200, 400);
                var lang = Lege(new PassText { Text = Lang, MaxSchrift = 80 }, 1200, 400);

                Assert.AreEqual(80, kurz.Schrift, "Kurzer Text darf nicht riesig werden und nicht schrumpfen.");
                Assert.IsTrue(lang.Schrift is > 20 and < 80, $"Schrift {lang.Schrift:F1}");

                lang.Measure(new Size(1200, double.PositiveInfinity));
                Lege(lang, 1200, 400);
                Assert.IsTrue(lang.DesiredSize.Height <= 400, $"Abgeschnitten: {lang.DesiredSize.Height:F0} hoch.");
            });

        /// <summary>Verdeckte Antworten zählen für die Schriftgröße, stehen aber nirgends.</summary>
        [TestMethod]
        public void AHiddenAnswerCountsForTheSizeButIsNeverWritten()
            => UiTestHost.Run(() =>
            {
                var text = Lege(new PassText { Text = "", Messtext = Lang, MaxSchrift = 80 }, 1200, 400);

                Assert.IsTrue(text.Schrift < 80, "Der Messtext hat nicht mitgezählt.");
                Assert.AreEqual("", ((TextBlock)System.Windows.Media.VisualTreeHelper.GetChild(text, 0)).Text);
            });

        [TestMethod]
        public void AGroupSharesTheSmallestSizeAndGrowsBackWhenTheLongTextLeaves()
            => UiTestHost.Run(() =>
            {
                var kurz = new PassText { Text = "Wien", MaxSchrift = 80 };
                var lang = new PassText { Text = Lang, MaxSchrift = 80 };
                var reihe = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Children = { kurz, lang } };
                PassGruppe.SetAktiv(reihe, true);

                var fenster = new Window { Content = reihe, Width = 1200, Height = 500, ShowActivated = false };
                fenster.Show();

                try
                {
                    Pump();
                    Assert.AreEqual(lang.Schrift, kurz.Schrift, 0.01, "Vier Antworten in vier Größen.");
                    Assert.IsTrue(kurz.Schrift < 80);

                    reihe.Children.Remove(lang);
                    Pump();
                    Assert.AreEqual(80, kurz.Schrift, "Der entfernte Text drückt weiter auf die Größe.");
                }
                finally
                {
                    fenster.Close();
                }
            });

        [TestMethod]
        [DataRow(300, 100, true)]
        [DataRow(100, 200, false)]
        public void AWidePictureStandsAboveItsTextAndATallOneBeside(double breite, double hoehe, bool untereinander)
            => UiTestHost.Run(() =>
            {
                var bild = new Viewbox { Child = new Border { Width = breite, Height = hoehe } };
                var text = new Border { Width = 200, Height = 60 };

                Lege(new MedienTextPanel { Children = { bild, text } }, 1600, 700);

                var panel = (MedienTextPanel)bild.Parent;
                var b = bild.TranslatePoint(new Point(), panel);
                var t = text.TranslatePoint(new Point(), panel);

                Assert.AreEqual(untereinander, t.Y >= b.Y + bild.ActualHeight, "falsch angeordnet");
                Assert.AreEqual(!untereinander, t.X >= b.X + bild.ActualWidth, "falsch angeordnet");
            });
    }
}
