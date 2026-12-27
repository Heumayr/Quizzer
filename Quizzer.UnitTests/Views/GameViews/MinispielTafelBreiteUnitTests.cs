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

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>Auf der Minispiel-Tafel bleibt der Name lesbar, auch wenn der Satz daneben lang ist (M82).</summary>
    [TestClass]
    public class MinispielTafelBreiteUnitTests
    {
        private static IEnumerable<TextBlock> Texte(DependencyObject wurzel)
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(wurzel); i++)
            {
                var kind = VisualTreeHelper.GetChild(wurzel, i);

                if (kind is TextBlock text)
                    yield return text;

                foreach (var tiefer in Texte(kind))
                    yield return tiefer;
            }
        }

        private static ReaktionStepView Tafel(params ReaktionTafelZeile[] zeilen)
        {
            var frage = (MinigameQuestion)Factory.CreateNewQuestion(QuestionType.Minigame);
            MinigameProfiles.For(MinigameKind.RobberAndGuard).ApplyDefaults(frage);

            var fenster = new CurrentQuestionViewModel { Coordinate = new GameGridCoordinate { QuestionBase = frage } };
            var tafel = new ReaktionStepView
            {
                DataContext = new QuestionStepViewContext { Owner = fenster, Step = new QuestionStepResource { Id = Guid.NewGuid() } },
            };

            fenster.Reaktion.Zeige("Alle haben gewählt", zeilen);
            tafel.Measure(new Size(1280, 720));
            tafel.Arrange(new Rect(0, 0, 1280, 720));
            tafel.UpdateLayout();

            return tafel;
        }

        [TestMethod]
        [DataRow("bestiehlt Bernadette – am Schild gescheitert", false)]
        [DataRow("Teil 3 von 5, 2 Fehlversuche", true)]
        public void ALongSentenceNeverPushesTheNameAway(string satz, bool mitBalken)
        {
            UiTestHost.Run(() =>
            {
                var tafel = Tafel(
                    new ReaktionTafelZeile("Annemarie", satz, true, mitBalken ? 0.5 : null),
                    new ReaktionTafelZeile("Bert", "schützt sich", false));

                foreach (var name in new[] { "Annemarie", "Bert" })
                {
                    var text = Texte(tafel).Single(t => t.Text == name);

                    Assert.IsTrue(text.ActualWidth >= Gebraucht(text), $"„{name}“ hat nur {text.ActualWidth:0} von {Gebraucht(text):0} Punkten.");
                }
            });
        }

        /// <summary>Wie breit der Text ohne jede Enge wäre.</summary>
        private static double Gebraucht(TextBlock text)
        {
            var probe = new TextBlock { Text = text.Text, FontSize = text.FontSize, FontFamily = text.FontFamily, FontWeight = text.FontWeight };
            probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

            return Math.Floor(probe.DesiredSize.Width);
        }
    }
}
