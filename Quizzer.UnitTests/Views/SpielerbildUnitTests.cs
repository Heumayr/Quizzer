using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Models.Base;
using Quizzer.Views;
using Quizzer.Views.GameViews.Sub;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Quizzer.UnitTests.Views
{
    /// <summary>
    /// Das Bild eines Mitspielers in der Liste „Mitspieler" und im Editor (M43) - nur, wenn eins
    /// hinterlegt ist. Gelesen wird der aufgebaute Baum, nicht das ViewModel.
    /// </summary>
    [TestClass]
    public class SpielerbildUnitTests
    {
        private readonly List<string> angelegt = new();

        [TestCleanup]
        public void TearDown()
        {
            foreach (var datei in angelegt.Where(File.Exists))
                File.Delete(datei);
        }

        /// <summary>Legt ein echtes PNG der Breite <paramref name="breite"/> im Datenordner ab und liefert den relativen Namen.</summary>
        private string Bild(int breite, string? name = null)
        {
            name ??= $"spielerbild-{Guid.NewGuid():N}.png";
            var pfad = Path.Combine(Settings.FilePathQuizzer, name);
            var punkte = new byte[breite * breite * 4];
            Array.Fill(punkte, (byte)200);
            var kodierer = new PngBitmapEncoder();
            kodierer.Frames.Add(BitmapFrame.Create(BitmapSource.Create(breite, breite, 96, 96, PixelFormats.Bgra32, null, punkte, breite * 4)));
            using (var strom = File.Create(pfad))
                kodierer.Save(strom);
            angelegt.Add(pfad);
            return name;
        }

        private static object? Wandle(string? name)
            => new SpielerbildConverter().Convert(name, typeof(ImageSource), null, CultureInfo.InvariantCulture);

        [TestMethod]
        public void OnlyAReadablePictureBecomesAnImage()
        {
            Assert.IsNull(Wandle(""), "Ohne Bild darf nichts erscheinen.");
            Assert.IsNull(Wandle("gibt-es-nicht.png"));

            var kaputt = $"kaputt-{Guid.NewGuid():N}.png";
            File.WriteAllText(Path.Combine(Settings.FilePathQuizzer, kaputt), "kein Bild");
            angelegt.Add(Path.Combine(Settings.FilePathQuizzer, kaputt));
            Assert.IsNull(Wandle(kaputt), "Eine unlesbare Datei muss leer bleiben, nicht werfen.");

            Assert.AreEqual(3, ((BitmapSource)Wandle(Bild(3))!).PixelWidth);
        }

        /// <summary>
        /// Ein neu gewähltes Bild landet unter demselben Namen (die Spieler-Id) - es muss das neue
        /// zeigen, nicht das aus dem Bildzwischenspeicher von WPF.
        /// </summary>
        [TestMethod]
        public void AReplacedPictureShowsTheNewOne()
        {
            var name = Bild(2);
            Assert.AreEqual(2, ((BitmapSource)Wandle(name)!).PixelWidth);

            Bild(5, name);

            Assert.AreEqual(5, ((BitmapSource)Wandle(name)!).PixelWidth);
        }

        /// <summary>
        /// Dasselbe in den Spielansichten: sie banden den Pfad als Zeichenkette. WPF hielt die Datei damit offen (das Ersetzen
        /// scheiterte, gemessen) - jetzt laden sie wie Liste und Editor.
        /// </summary>
        [TestMethod]
        [DataRow(typeof(UcPlayerStatsView))]
        [DataRow(typeof(UcPlayerScoreTile))]
        [DataRow(typeof(UcPlayerResultView))]
        public void AGameViewShowsAReplacedPictureAndLeavesTheFileFree(Type ansicht)
        {
            var name = Bild(2);
            var kontext = new { PlayerImagePath = Path.Combine(Settings.FilePathQuizzer, name) };

            UiTestHost.Run(() =>
            {
                Assert.AreEqual(2, BildbreiteIn(ansicht, kontext));
                Bild(5, name);
                Assert.AreEqual(5, BildbreiteIn(ansicht, kontext), "Die Ansicht zeigt noch das alte Bild.");
            });
        }

        private static int BildbreiteIn(Type ansicht, object kontext)
        {
            var view = (FrameworkElement)Activator.CreateInstance(ansicht)!;
            view.DataContext = kontext;
            view.Measure(new Size(600, 600));
            view.Arrange(new Rect(0, 0, 600, 600));
            view.UpdateLayout();

            return Nachfahren<Border>(view).Select(b => b.Background).OfType<ImageBrush>()
                .Where(p => System.Windows.Data.BindingOperations.GetBinding(p, ImageBrush.ImageSourceProperty)?.Path.Path == "PlayerImagePath")
                .Select(p => ((BitmapSource)p.ImageSource).PixelWidth).Single();
        }

        [TestMethod]
        public void TheListShowsThePictureOnlyWhereThereIsOne()
        {
            var mit = new Player { Id = Guid.NewGuid(), Designation = "Mit Bild", UserPictureFileName = Bild(4) };
            var ohne = new Player { Id = Guid.NewGuid(), Designation = "Ohne Bild" };

            UiTestHost.Run(() =>
            {
                var view = new PlayersView();
                var inhalt = (FrameworkElement)view.Content;
                var tabelle = Nachfahren<DataGrid>(inhalt).Single();
                tabelle.ItemsSource = new[] { mit, ohne };

                inhalt.Measure(new Size(800, 450));
                inhalt.Arrange(new Rect(0, 0, 800, 450));
                inhalt.UpdateLayout();

                var bilder = Nachfahren<Image>(tabelle).ToList();
                Assert.AreEqual(2, bilder.Count, "Je Zeile ein Bildplatz.");
                Assert.IsNotNull(bilder.Single(b => ((Player)b.DataContext).Designation == "Mit Bild").Source);
                Assert.IsNull(bilder.Single(b => ((Player)b.DataContext).Designation == "Ohne Bild").Source);

                view.Close();
            });
        }

        [TestMethod]
        public void TheEditorShowsThePicture()
        {
            var spieler = new Player { Id = Guid.NewGuid(), Designation = "Mit Bild", UserPictureFileName = Bild(6) };

            UiTestHost.Run(() =>
            {
                var view = new EditPlayerView();
                ((EditPlayerViewModel)view.DataContext).Player = spieler;
                var inhalt = (FrameworkElement)view.Content;
                inhalt.Measure(new Size(1000, 560));
                inhalt.Arrange(new Rect(0, 0, 1000, 560));
                inhalt.UpdateLayout();

                var bild = Nachfahren<Image>(inhalt).Single();
                Assert.AreEqual(6, ((BitmapSource)bild.Source).PixelWidth);
                Assert.IsTrue(bild.ActualWidth > 0, "Das Bild steht im Fenster, hat aber keine Größe.");

                view.Close();
            });
        }

        private static IEnumerable<T> Nachfahren<T>(DependencyObject wurzel) where T : DependencyObject
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(wurzel); i++)
            {
                var kind = VisualTreeHelper.GetChild(wurzel, i);
                if (kind is T t)
                    yield return t;
                foreach (var tiefer in Nachfahren<T>(kind))
                    yield return tiefer;
            }
        }
    }
}
