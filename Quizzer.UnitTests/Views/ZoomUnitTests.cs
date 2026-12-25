using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.Base.Zoom;
using Quizzer.DataModels;
using Quizzer.Views.GameViews;
using Quizzer.Views.GameViews.QuestionViews.Typed.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Quizzer.UnitTests.Views
{
    /// <summary>M67: der Zoom aller Fenster vor dem Spiel.</summary>
    [TestClass]
    public class ZoomUnitTests
    {
        private static readonly Type[] Spielfenster =
        [
            typeof(GameMasterView), typeof(QuestionMasterView), typeof(GamePlayerView), typeof(PlayersResultView), typeof(JokerView),
        ];

        [TestInitialize]
        [TestCleanup]
        public void Originalgroesse() => UiTestHost.Run(Zoomstufe.Aktuell.Zuruecksetzen);

        private static void ZoomeAuf(double faktor)
        {
            Zoomstufe.Aktuell.Zuruecksetzen();
            while (Zoomstufe.Aktuell.Faktor < faktor)
                Zoomstufe.Aktuell.Groesser();
        }

        private static void Abarbeiten() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);

        private static WindowBase Zeige(double breite = 400, double hoehe = 300, string? ablage = null)
        {
            // BeginInit/EndInit wie beim Lesen von XAML - der Zoom haengt sich an, wenn die Groesse feststeht.
            var fenster = new WindowBase();
            fenster.BeginInit();
            fenster.Content = new Button { Content = "Probe", Width = 100, Height = 40 };
            fenster.Width = breite;
            fenster.Height = hoehe;
            fenster.Left = fenster.Top = 0;
            fenster.ShowInTaskbar = fenster.ShowActivated = false;
            fenster.PlacementKey = ablage ?? Guid.NewGuid().ToString();
            fenster.EndInit();

            fenster.Show();
            Abarbeiten();
            return fenster;
        }

        private static double Massstab(WindowBase fenster)
        {
            var knopf = (Button)fenster.Content;
            return knopf.TransformToAncestor(fenster).TransformBounds(new Rect(0, 0, 100, 40)).Width / 100;
        }

        [TestMethod]
        [DataRow(1d, 100d, 100d, null, null, DisplayName = "ohne Zoom nie Rollbalken, auch wenn es eng ist")]
        [DataRow(1.5, 1200d, 900d, null, null, DisplayName = "der Platz reicht")]
        [DataRow(1.5, 1000d, 900d, 800d, null, DisplayName = "zu schmal")]
        [DataRow(1.5, 1300d, 700d, null, 500d, DisplayName = "zu niedrig")]
        [DataRow(1.5, 1210d, 700d, 800d, 500d, DisplayName = "der senkrechte Balken macht es zu schmal")]
        [DataRow(1.5, 1000d, 760d, 800d, 500d, DisplayName = "der waagrechte Balken macht es zu niedrig")]
        [DataRow(1.5, double.PositiveInfinity, double.PositiveInfinity, null, null, DisplayName = "unbegrenzt")]
        public void ScrollBarsAppearOnlyWhereTheContentWouldBeSquashed(double faktor, double breite, double hoehe, double? haltBreite, double? haltHoehe)
            => Assert.AreEqual((haltBreite, haltHoehe), Zoomflaeche.Auslegung(new Size(breite, hoehe), new Size(800, 500), faktor, 17, 17));

        [TestMethod]
        [DataRow(0d, 1d)]
        [DataRow(-3d, 1d)]
        [DataRow(double.NaN, 1d)]
        [DataRow(1.3, 1.25)]
        [DataRow(99d, 2.5)]
        public void AnOddValueInTheSettingsFileBecomesAUsableStep(double gelesen, double erwartet)
            => Assert.AreEqual(erwartet, Zoomstufe.NaechsteStufe(gelesen));

        [TestMethod]
        public void ZoomingGrowsContentAndWindowAndGoesBackExactly() => UiTestHost.Run(() =>
        {
            var fenster = Zeige();

            try
            {
                Assert.AreEqual(1, Massstab(fenster), 0.01);

                ZoomeAuf(1.5);
                Abarbeiten();
                Assert.AreEqual(1.5, Massstab(fenster), 0.01, "Der Inhalt ist nicht mitgewachsen.");
                Assert.AreEqual(600, fenster.ActualWidth, 2, "Das Fenster ist nicht mitgewachsen.");
                Assert.AreEqual(450, fenster.ActualHeight, 2);

                Zoomstufe.Aktuell.Zuruecksetzen();
                Abarbeiten();
                Assert.AreEqual(1, Massstab(fenster), 0.01);
                Assert.AreEqual(400, fenster.ActualWidth, 2);
                Assert.AreEqual(300, fenster.ActualHeight, 2);
            }
            finally
            {
                fenster.Close();
            }
        });

        [TestMethod]
        public void AWindowNeverGrowsBeyondTheScreenAndStillReturnsToItsSize() => UiTestHost.Run(() =>
        {
            var fenster = Zeige(1000, 700);

            try
            {
                ZoomeAuf(2.5);
                Abarbeiten();
                var platz = Bildschirm.Arbeitsflaeche(fenster);
                Assert.IsTrue(fenster.ActualWidth <= platz.Width + 1 && fenster.ActualHeight <= platz.Height + 1,
                    $"{fenster.ActualWidth}x{fenster.ActualHeight} auf {platz}");

                Zoomstufe.Aktuell.Zuruecksetzen();
                Abarbeiten();
                Assert.AreEqual(1000, fenster.ActualWidth, 2, "Die Grenze des Bildschirms hat die eigene Größe überschrieben.");
            }
            finally
            {
                fenster.Close();
            }
        });

        [TestMethod]
        public void TheRememberedSizeFitsEveryStep() => UiTestHost.Run(() =>
        {
            var ablage = "zoom-" + Guid.NewGuid();
            ZoomeAuf(1.5);

            var erstes = Zeige(ablage: ablage);
            Assert.AreEqual(600, erstes.ActualWidth, 2, "Ein neues Fenster öffnet nicht vergrößert.");
            erstes.Width = 750; // die Hand am Fensterrand
            Abarbeiten();
            erstes.Close();

            Zoomstufe.Aktuell.Zuruecksetzen();
            var zweites = Zeige(ablage: ablage);

            try
            {
                Assert.AreEqual(500, zweites.ActualWidth, 2, "Die gemerkte Größe gilt nur für die Stufe, in der sie entstand.");
            }
            finally
            {
                zweites.Close();
            }
        });

        [TestMethod]
        public void KeysChangeTheStepAndOthersPassThrough() => UiTestHost.Run(() =>
        {
            Assert.IsTrue(Fensterzoom.Bediene(Key.OemPlus));
            Assert.IsTrue(Fensterzoom.Bediene(Key.Add));
            Assert.AreEqual(1.25, Zoomstufe.Aktuell.Faktor);
            Assert.AreEqual(1.25, UserSettings.Load().Zoom, "Die Stufe wurde nicht gemerkt.");
            Assert.AreEqual("125 %", Zoomstufe.Aktuell.Text);

            Assert.IsTrue(Fensterzoom.Bediene(Key.OemMinus));
            Assert.AreEqual(1.1, Zoomstufe.Aktuell.Faktor);

            Assert.IsFalse(Fensterzoom.Bediene(Key.S), "Strg+S gehört dem Fenster.");

            Assert.IsTrue(Fensterzoom.Bediene(Key.D0));
            Assert.IsTrue(Fensterzoom.Bediene(Key.Subtract));
            Assert.AreEqual(1, Zoomstufe.Aktuell.Faktor, "Kleiner als Originalgröße gibt es nicht.");
        });

        /// <summary>Erklärung und Kontextmenü liegen nicht im Baum des Fensters - ohne eigene Bindung blieben sie klein.</summary>
        [TestMethod]
        public void ToolTipsGrowWithTheirWindow() => UiTestHost.Run(() =>
        {
            var fenster = Zeige();
            var erklaerung = new ToolTip { Content = "Erklärung", PlacementTarget = (Button)fenster.Content, Placement = PlacementMode.Bottom };

            try
            {
                ZoomeAuf(2);
                erklaerung.IsOpen = true;
                Abarbeiten();
                Assert.AreEqual(2, erklaerung.LayoutTransform.Value.M11, 0.01);

                Zoomstufe.Aktuell.Zuruecksetzen();
                Abarbeiten();
                Assert.AreEqual(1, erklaerung.LayoutTransform.Value.M11, 0.01);

                // Im Spielfenster bleibt auch die Erklaerung, wie sie ist.
                ZoomeAuf(2);
                erklaerung.PlacementTarget = new Button();
                Abarbeiten();
                Assert.AreEqual(1, erklaerung.LayoutTransform.Value.M11, 0.01);
            }
            finally
            {
                erklaerung.IsOpen = false;
                fenster.Close();
            }
        });

        [TestMethod]
        public void OnlyTheWindowsOfTheRunningGameStayAsTheyAre() => UiTestHost.Run(() =>
        {
            var ohne = new List<Type>();

            foreach (var typ in AllWindowsBuildUnitTests.Fenster)
            {
                using var wegraeumen = new FensterAufraeumer(typ);
                if (!((WindowBase)wegraeumen.Fenster).Zoombar)
                    ohne.Add(typ);
            }

            CollectionAssert.AreEquivalent(Spielfenster, ohne);
            Assert.AreEqual(typeof(MediaPreviewWindow), typeof(MediaPreviewWindow).GetProperty(nameof(WindowBase.Zoombar))!.DeclaringType);
        });

        /// <summary>
        /// Auf der größten Stufe auf einem Bildschirm mit 1920x1080: was nicht in einer eigenen Rollfläche liegt, ragt nicht
        /// aus dem Inhalt - sonst käme man an den Knopf unten nicht mehr heran, auch nicht mit den Rollbalken des Zooms.
        /// </summary>
        [TestMethod]
        public void AtTheLargestStepEverythingStaysReachable()
        {
            var funde = new List<string>();
            var gemessen = 0;

            UiTestHost.Run(() =>
            {
                ZoomeAuf(2.5);

                foreach (var typ in AllWindowsBuildUnitTests.Fenster.Except(Spielfenster))
                {
                    using var wegraeumen = new FensterAufraeumer(typ);
                    var fenster = wegraeumen.Fenster;
                    fenster.ApplyTemplate();
                    var flaeche = (Zoomflaeche)fenster.Template.FindName("PART_Zoom", fenster);
                    var platz = new Size(1904, fenster.SizeToContent == SizeToContent.Height ? double.PositiveInfinity : 1001);

                    flaeche.Measure(platz);
                    flaeche.Arrange(new Rect(0, 0, platz.Width, double.IsInfinity(platz.Height) ? flaeche.DesiredSize.Height : platz.Height));
                    flaeche.UpdateLayout();

                    var inhalt = (FrameworkElement)flaeche.Content;
                    gemessen++;

                    foreach (var e in Nachkommen(inhalt).Where(e => e.IsVisibleInTree(inhalt) && !InEigenerRollflaeche(e, inhalt)))
                    {
                        var ecke = e.TranslatePoint(new Point(e.ActualWidth, e.ActualHeight), inhalt);
                        if (ecke.X > inhalt.ActualWidth + 1 || (e is ButtonBase && ecke.Y > inhalt.ActualHeight + 1))
                            funde.Add($"{typ.Name}: {e.GetType().Name} bis {ecke.X:0}/{ecke.Y:0} von {inhalt.ActualWidth:0}/{inhalt.ActualHeight:0}");
                    }
                }
            });

            Assert.AreEqual(AllWindowsBuildUnitTests.Fenster.Length - Spielfenster.Length, gemessen);
            Assert.AreEqual(0, funde.Count, string.Join(Environment.NewLine, funde));
        }

        private static IEnumerable<FrameworkElement> Nachkommen(DependencyObject wurzel)
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(wurzel); i++)
            {
                var kind = VisualTreeHelper.GetChild(wurzel, i);
                if (kind is FrameworkElement element)
                    yield return element;
                foreach (var tiefer in Nachkommen(kind))
                    yield return tiefer;
            }
        }

        private static bool InEigenerRollflaeche(DependencyObject element, DependencyObject bis)
        {
            for (var e = VisualTreeHelper.GetParent(element); e != null && e != bis; e = VisualTreeHelper.GetParent(e))
            {
                if (e is ScrollViewer)
                    return true;
            }

            return false;
        }
    }

    internal static class ZoomTestHelfer
    {
        /// <summary>Ob das Element samt allen Eltern bis zur Wurzel gezeigt wird - <c>IsVisible</c> ist ohne gezeigtes Fenster immer falsch.</summary>
        internal static bool IsVisibleInTree(this FrameworkElement element, DependencyObject bis)
        {
            if (element.ActualWidth <= 0 || element.ActualHeight <= 0)
                return false;

            for (DependencyObject? e = element; e != null && e != bis; e = VisualTreeHelper.GetParent(e))
            {
                if (e is UIElement { Visibility: not Visibility.Visible })
                    return false;
            }

            return true;
        }
    }
}
