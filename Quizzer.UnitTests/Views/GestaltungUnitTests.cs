using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.Base.Zoom;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Quizzer.UnitTests.Views
{
    /// <summary>M74: Rollbalken, Fensterrahmen und Abstufungen gelten überall, ohne dass ein Fenster etwas dafür tut.</summary>
    [TestClass]
    public class GestaltungUnitTests
    {
        private static IEnumerable<T> Alle<T>(DependencyObject wurzel) where T : DependencyObject
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(wurzel); i++)
            {
                var kind = VisualTreeHelper.GetChild(wurzel, i);

                if (kind is T treffer)
                    yield return treffer;

                foreach (var tiefer in Alle<T>(kind))
                    yield return tiefer;
            }
        }

        private static void LegeAus(FrameworkElement element, double breite, double hoehe)
        {
            element.Measure(new Size(breite, hoehe));
            element.Arrange(new Rect(0, 0, breite, hoehe));
            element.UpdateLayout();
        }

        private static int Helligkeit(Brush pinsel) => pinsel is SolidColorBrush s ? s.Color.R + s.Color.G + s.Color.B : -1;

        [TestMethod]
        public void EveryScrollBarIsSlimAndItsHandleStaysGrabbable() => UiTestHost.Run(() =>
        {
            var flaeche = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Visible,
                VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
                Content = new Border { Width = 90000, Height = 90000 },
            };
            LegeAus(flaeche, 300, 300);

            var balken = Alle<ScrollBar>(flaeche).ToList();
            Assert.AreEqual(2, balken.Count);

            foreach (var b in balken)
            {
                var senkrecht = b.Orientation == Orientation.Vertical;
                Assert.AreEqual(Zoomflaeche.Balkenstaerke, senkrecht ? b.ActualWidth : b.ActualHeight, $"{b.Orientation}: nicht schmal");

                var griff = Alle<Thumb>(b).Single();
                Assert.IsTrue((senkrecht ? griff.ActualHeight : griff.ActualWidth) >= 28, $"{b.Orientation}: der Griff ist bei langem Inhalt zu klein");
                var ton = Alle<Border>(griff).Where(g => g.Background is SolidColorBrush { Color.A: > 0 }).Max(g => Helligkeit(g.Background));
                Assert.IsTrue(ton is > 3 * 0x2B and < 3 * 0x55, $"{b.Orientation}: der Griff ist zu hell oder unsichtbar");
                Assert.AreEqual(2, Alle<RepeatButton>(b).Count(), $"{b.Orientation}: nur die Bahn, keine Pfeile");
            }
        });

        [TestMethod]
        public void TableRowsAlternateAndTheHeaderStandsOut() => UiTestHost.Run(() =>
        {
            var tabelle = new DataGrid { AutoGenerateColumns = false, CanUserAddRows = false, ItemsSource = new[] { "eins", "zwei", "drei" } };
            tabelle.Columns.Add(new DataGridTextColumn { Header = "Wort", Binding = new System.Windows.Data.Binding(), Width = 100 });

            // Zeilen entstehen erst in einem gezeigten Fenster.
            var fenster = new Window { Content = tabelle, Width = 300, Height = 300, ShowActivated = false, ShowInTaskbar = false };

            try
            {
                fenster.Show();
                fenster.UpdateLayout();

                var zeilen = Alle<DataGridRow>(tabelle).Select(z => Helligkeit(z.Background)).ToList();
                Assert.AreEqual(3, zeilen.Count);
                Assert.AreNotEqual(zeilen[0], zeilen[1], "Die Zeilen wechseln den Ton nicht.");
                Assert.AreEqual(zeilen[0], zeilen[2]);

                var kopf = Alle<DataGridColumnHeader>(tabelle).First(k => Equals(k.Content, "Wort"));
                Assert.IsTrue(Helligkeit(kopf.Background) > zeilen.Max(), "Der Tabellenkopf hebt sich nicht ab.");
            }
            finally
            {
                fenster.Close();
            }
        });

        /// <summary>Die Vorlage von Windows malte gesperrte Felder weiß - das Auffälligste im Fenster war, was man nicht bedienen kann.</summary>
        [TestMethod]
        public void ADisabledFieldStaysDark() => UiTestHost.Run(() =>
        {
            foreach (var feld in new Control[] { new TextBox(), new PasswordBox(), new ListBox(), new ListView() })
            {
                feld.IsEnabled = false;

                // Der Stil des Programms greift erst unter einem Elternteil.
                LegeAus(new Grid { Children = { feld } }, 200, 40);

                var flaechen = Alle<Border>(feld).Where(r => r.Background is SolidColorBrush { Color.A: > 0 }).ToList();
                Assert.AreNotEqual(0, flaechen.Count, $"{feld.GetType().Name}: keine Fläche gefunden");

                foreach (var rand in flaechen)
                    Assert.IsTrue(Helligkeit(rand.Background) < 300, $"{feld.GetType().Name}: {rand.Background}");
            }
        });

        [TestMethod]
        public void TheWindowFrameStandsOutFromTheWindowAndShowsWhichOneIsActive() => UiTestHost.Run(() =>
        {
            var fenster = new WindowBase();

            try
            {
                Assert.AreEqual(WindowBase.RahmenAktiv, fenster.ChromeBorderColor);
                Assert.AreEqual(WindowBase.Titelgrund, fenster.ChromeBackground);
                Assert.IsTrue(WindowBase.RahmenAktiv.R > WindowBase.RahmenRuhend.R);
                Assert.IsTrue(WindowBase.RahmenRuhend.R > WindowBase.Titelgrund.R);
                Assert.IsTrue(WindowBase.Titelgrund.R > ((SolidColorBrush)WindowBase.DunklerGrund).Color.R);
            }
            finally
            {
                fenster.Close();
            }
        });
    }
}
