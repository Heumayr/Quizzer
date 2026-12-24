using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Helpers;
using Quizzer.DataModels.Models.Base;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Views.GameViews.QuestionViews;
using Quizzer.Views.GameViews.QuestionViews.Typed;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>„Was am Ende steht" in der Rasteransicht: auf dem Abschluss zu sehen, vorher nie.</summary>
    [TestClass]
    public class AbschlussBannerUnitTests
    {
        private const string Aufloesung = "Weil Wien die Hauptstadt ist.";

        [TestMethod]
        [DataRow(QuestionType.MultipleChoice)]
        [DataRow(QuestionType.Ordering)]
        [DataRow(QuestionType.Matching)]
        [DataRow(QuestionType.TrueFalse)]
        public void TheFinishTextStandsOnTheBeamerOnlyAtTheEnd(QuestionType typ)
        {
            Assert.IsTrue(Zeigt(typ, Aufloesung, amAbschluss: true), "Der Abschlusstext fehlt am Ende.");
            Assert.IsFalse(Zeigt(typ, Aufloesung, amAbschluss: false), "Der Abschlusstext verrät die Lösung zu früh.");
        }

        /// <summary>Der vom Spiel ergänzte, leere Abschluss nimmt den Kacheln keinen Platz weg.</summary>
        [TestMethod]
        public void AnEmptyFinishShowsNoBanner()
            => Assert.IsFalse(Zeigt(QuestionType.MultipleChoice, abschluss: null, amAbschluss: true));

        private static bool Zeigt(QuestionType typ, string? abschluss, bool amAbschluss)
        {
            var sichtbar = false;

            UiTestHost.Run(() =>
            {
                var frage = Factory.CreateNewQuestion(typ);
                frage.Id = Guid.NewGuid();

                foreach (var (text, i) in new[] { "Wien", "Graz", "Linz" }.Select((t, i) => (t, i)))
                    frage.Steps.Add(new QuestionStepResource { Id = Guid.NewGuid(), SequenceNumber = (i + 1) * 10, StepText = text });

                if (abschluss != null)
                    frage.Steps.Add(new QuestionStepResource { Id = Guid.NewGuid(), SequenceNumber = 90, StepText = abschluss, IsFinish = true });

                frage.CalculateOrderdSteps();

                var ansicht = new MultipleChoiceStepView
                {
                    DataContext = new QuestionStepViewContext
                    {
                        Owner = new TestableCurrentQuestionViewModel
                        {
                            Coordinate = new GameGridCoordinate { Id = Guid.NewGuid(), QuestionBaseId = frage.Id, QuestionBase = frage },
                        },
                        DisplayLayoutMode = frage.StepDisplayLayoutMode,
                        Step = amAbschluss ? frage.OrderedSteps.Last() : frage.OrderedSteps[^2],
                    },
                };

                ansicht.Measure(new Size(1600, 900));
                ansicht.Arrange(new Rect(0, 0, 1600, 900));
                ansicht.UpdateLayout();

                sichtbar = Nachfahren<AbschlussBanner>(ansicht).Any(b => b.ActualHeight > 0
                    && Nachfahren<TextBlock>(b).Any(t => t.Name == "AbschlussText" && t.ActualWidth > 0));
            });

            return sichtbar;
        }

        private static IEnumerable<T> Nachfahren<T>(DependencyObject wurzel) where T : DependencyObject
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(wurzel); i++)
            {
                var kind = VisualTreeHelper.GetChild(wurzel, i);

                if (kind is T treffer)
                    yield return treffer;

                foreach (var tiefer in Nachfahren<T>(kind))
                    yield return tiefer;
            }
        }
    }
}
