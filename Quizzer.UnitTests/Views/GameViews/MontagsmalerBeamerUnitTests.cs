using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Helpers;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions.Minispiele;
using Quizzer.Views.GameViews;
using Quizzer.Views.GameViews.QuestionViews;
using Quizzer.Views.GameViews.QuestionViews.Typed;
using Quizzer.Views.GameViews.Sub;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>
    /// Das Bild des Montagsmalers auf der Minispiel-Tafel (M53): die Striche kommen in der Ansicht an, die Beamer und Spielleiter
    /// teilen, ohne tote Bindung, und jede neue Tafel nimmt das Bild weg. Gemessen am Baum, nicht an Bildpunkten.
    /// </summary>
    [TestClass]
    public class MontagsmalerBeamerUnitTests
    {
        private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);

                if (child is T hit)
                    yield return hit;

                foreach (var deeper in Descendants<T>(child))
                    yield return deeper;
            }
        }

        private static void Auslegen(FrameworkElement element)
        {
            element.Measure(new Size(1280, 720));
            element.Arrange(new Rect(0, 0, 1280, 720));
            element.UpdateLayout();
        }

        private static List<Polyline> Sichtbar(FrameworkElement tafel)
        {
            Auslegen(tafel);
            return Descendants<Polyline>(tafel).Where(l => l.IsVisible || l.ActualWidth > 0).ToList();
        }

        [TestMethod]
        public void TheStrokesReachTheSharedBoardWithoutDeadBindingsAndLeaveWithTheNextBoard()
        {
            UiTestHost.Run(() =>
            {
                using var wache = new BindingErrorWatch();
                var frage = (MinigameQuestion)Factory.CreateNewQuestion(QuestionType.Minigame);
                MinigameProfiles.For(MinigameKind.Drawing).ApplyDefaults(frage);
                var fenster = new CurrentQuestionViewModel { Coordinate = new GameGridCoordinate { QuestionBase = frage } };
                var tafel = new ReaktionStepView
                {
                    DataContext = new QuestionStepViewContext { Owner = fenster, Step = new QuestionStepResource { Id = Guid.NewGuid() } },
                };

                var blatt = new MalerBlatt(null);
                fenster.Reaktion.Zeige("Runde 1 von 3 – Anna malt, die anderen raten am Telefon!");
                fenster.Reaktion.ZeigeZeichnung(blatt);
                Assert.AreEqual(0, Sichtbar(tafel).Count);

                blatt.Wende(new(MalerSchritt.Strich, new(1, 1, 1, [10, 10, 500, 400])));
                blatt.Wende(new(MalerSchritt.Strich, new(2, 0, 0, [20, 20, 30, 30])));
                blatt.Wende(new(MalerSchritt.Strich, new(2, 0, 0, [40, 40])));

                var linien = Sichtbar(tafel);
                Assert.AreEqual(2, linien.Count, "Die Striche erreichen die Tafel nicht.");
                Assert.AreEqual(3, linien[1].Points.Count, "Ein Strich waechst am Beamer nicht mit.");
                Assert.AreEqual(0, wache.Errors.Count, "Bindungen des Bildes greifen ins Leere: " + string.Join(" || ", wache.Errors));

                fenster.Reaktion.Zeige("Minispiel abgebrochen – diese Runde zählt nicht");
                Assert.IsNull(fenster.Reaktion.Zeichnung);
                Assert.AreEqual(0, Sichtbar(tafel).Count, "Das Bild steht über der neuen Tafel.");
            });
        }
    }
}
