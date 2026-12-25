using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.ViewModels;
using Quizzer.Views.GameViews;
using Quizzer.Views.GameViews.Sub;
using Quizzer.Views.HelperViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>
    /// Kein Text am Beamer wird abgeschnitten (Meldung 2026-12-25): lange Kategorien im Raster, lange Namen auf den Karten
    /// der Siegerehrung. Gemessen an der ausgelegten Fläche, auch in der voreingestellten kleinen Zelle und mit Sonderregel.
    /// </summary>
    [TestClass]
    public class BeamerTexteUnitTests
    {
        [TestMethod]
        [DataRow("Team gegen Team", 120, 100)]
        [DataRow("Naturwissenschaften", 120, 100)]
        [DataRow("Donaudampfschifffahrtsgesellschaftskapitän", 120, 100)]
        [DataRow("Persönlichkeiten der österreichischen Geschichte", 180, 100)]
        [DataRow("Persönlichkeiten der österreichischen Geschichte", 120, 100)]
        public void ALongCategoryFitsIntoItsCell(string kategorie, double breite, double hoehe)
        {
            UiTestHost.Run(() =>
            {
                var zelle = new UcCellViewPlay
                {
                    DataContext = new GameGridCoordinateViewModel(new GameGridCoordinate { Id = Guid.NewGuid(), SpecialRule = CellSpecialRule.Stake, SpecialRuleAnnounced = true })
                    {
                        ColumnHeader = new HeaderEntryViewModel(new Header { Designation = kategorie }, isColumnHeader: true),
                        RowHeader = new HeaderEntryViewModel(new Header { Designation = "1000" }, isColumnHeader: false),
                    },
                };
                LegeAus(zelle, breite, hoehe);

                PruefeAlleTexteLiegenInnen(zelle, $"{kategorie}/1000");
            });
        }

        [TestMethod]
        public void ALongNameKeepsClearOfThePlacement()
        {
            UiTestHost.Run(() =>
            {
                const string Name = "Maximilian der Unbesiegbare von Oberösterreich";
                var karte = new UcPlayerStatsView
                {
                    DataContext = new PlayerStatsContext { Player = new Player { Id = Guid.NewGuid(), Designation = Name, DisplayName = "Max" }, Placement = 12 },
                };
                LegeAus(karte, 220, 340);

                PruefeAlleTexteLiegenInnen(karte, Name);
                var name = Rahmen(Texte(karte).Single(t => t.Text == Name), karte);
                var platz = Rahmen(Texte(karte).Single(t => t.Text == "12."), karte);
                Assert.IsFalse(name.IntersectsWith(platz), $"Der Name ({name}) liegt auf der Platzziffer ({platz}).");
            });
        }

        private static void LegeAus(FrameworkElement ansicht, double breite, double hoehe)
        {
            ansicht.Measure(new Size(breite, hoehe));
            ansicht.Arrange(new Rect(0, 0, breite, hoehe));
            ansicht.UpdateLayout();
        }

        private static void PruefeAlleTexteLiegenInnen(FrameworkElement ansicht, string erwartet)
        {
            var texte = Texte(ansicht).ToList();
            Assert.IsTrue(texte.Any(t => t.Text == erwartet), $"'{erwartet}' steht gar nicht da.");

            var flaeche = new Rect(-0.5, -0.5, ansicht.ActualWidth + 1, ansicht.ActualHeight + 1);
            foreach (var text in texte)
            {
                Assert.IsTrue(flaeche.Contains(Rahmen(text, ansicht)), $"'{text.Text}' ragt aus der Fläche: {Rahmen(text, ansicht)}.");
                Assert.IsNull(Beschnitt(text), $"'{text.Text}' wird abgeschnitten.");
            }
        }

        private static Geometry? Beschnitt(FrameworkElement element) =>
            System.Windows.Controls.Primitives.LayoutInformation.GetLayoutClip(element);

        private static Rect Rahmen(FrameworkElement element, Visual bezug) =>
            element.TransformToAncestor(bezug).TransformBounds(new Rect(element.RenderSize));

        private static IEnumerable<TextBlock> Texte(DependencyObject wurzel)
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(wurzel); i++)
            {
                var kind = VisualTreeHelper.GetChild(wurzel, i);
                if (kind is UIElement { Visibility: not Visibility.Visible })
                    continue;
                if (kind is TextBlock { Text.Length: > 0 } text)
                    yield return text;
                foreach (var tiefer in Texte(kind))
                    yield return tiefer;
            }
        }
    }
}
