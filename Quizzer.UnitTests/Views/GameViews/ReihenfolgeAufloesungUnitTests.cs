using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Helpers;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Views.GameViews.QuestionViews;
using Quizzer.Views.GameViews.QuestionViews.Typed;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>
    /// Bei der Auflösung ordnen sich die Elemente einer Reihenfolgefrage (Nutzerwunsch 2026-12-27). Vorher blieben sie gemischt
    /// stehen und trugen nur ihren Platz als Zahl.
    /// </summary>
    [TestClass]
    public class ReihenfolgeAufloesungUnitTests
    {
        private static readonly string[] Gemischt = ["Neuzeit", "Steinzeit", "Mittelalter", "Antike"];
        private static readonly string[] Richtig = ["Steinzeit", "Antike", "Mittelalter", "Neuzeit"];

        [TestMethod]
        public void TheElementsStandInOrderOnlyAtTheEnd()
            => UiTestHost.Run(() =>
            {
                CollectionAssert.AreEqual(Gemischt, Texte(Kontext(QuestionType.Ordering, amAbschluss: false)), "Die Lösung steht zu früh da.");

                foreach (var spielleitung in new[] { false, true })
                {
                    var ende = Kontext(QuestionType.Ordering, amAbschluss: true, spielleitung);

                    CollectionAssert.AreEqual(Richtig, Texte(ende));
                    CollectionAssert.AreEqual(new[] { "B", "D", "C", "A" }, ende.DisplaySteps.Select(d => d.QuestionViewKey).ToArray(),
                        "Die Taste gehört zum Element - sonst passt die Abgabe auf der Karte nicht mehr dazu.");
                }
            });

        /// <summary>Die anderen Typen derselben Ansicht behalten ihre Plätze, auch wenn ein Element noch eine Platznummer trägt.</summary>
        [TestMethod]
        [DataRow(QuestionType.MultipleChoice)]
        [DataRow(QuestionType.Matching)]
        [DataRow(QuestionType.TrueFalse)]
        public void OtherTypesStayWhereTheyAre(QuestionType typ)
            => UiTestHost.Run(() =>
            {
                var ende = Kontext(typ, amAbschluss: true);

                CollectionAssert.AreEqual(Gemischt, Texte(ende));
                Assert.IsTrue(ende.DisplaySteps.All(d => d.WandertVon == default));
            });

        /// <summary>Ein Element ohne Platz (umgewandelte Frage) steht hinten, statt vor dem ersten.</summary>
        [TestMethod]
        public void AnElementWithoutAPlaceComesLast()
            => UiTestHost.Run(() =>
                CollectionAssert.AreEqual(new[] { "Antike", "Mittelalter", "Neuzeit", "Steinzeit" },
                    Texte(Kontext(QuestionType.Ordering, amAbschluss: true, ohnePlatz: "Steinzeit"))));

        /// <summary>
        /// Gemessen am Bild: jede Kachel beginnt dort, wo sie bis eben stand, und endet auf ihrem richtigen Platz. Beim
        /// Spielleiter und mit abgeschalteten Bewegungen steht sie sofort dort.
        /// </summary>
        [TestMethod]
        [DataRow(true, false)]
        [DataRow(false, false)]
        [DataRow(true, true)]
        public void TheTilesWanderFromTheirOldPlaceToTheRightOne(bool bewegt, bool spielleitung)
            => UiTestHost.Run(() =>
            {
                var (vorher, schema) = (Bewegung.Aktiv, Bewegung.Schema);
                Bewegung.Aktiv = false;
                var ansicht = new MultipleChoiceStepView { DataContext = Kontext(QuestionType.Ordering, amAbschluss: false, spielleitung) };
                var fenster = new Window { Content = ansicht, Width = 1000, Height = 600, ShowActivated = false };
                fenster.Show();

                try
                {
                    Pump();
                    var alt = Plaetze(ansicht);

                    Bewegung.Aktiv = bewegt;
                    Bewegung.Schema = AnimationScheme.Neon;
                    ansicht.DataContext = Kontext(QuestionType.Ordering, amAbschluss: true, spielleitung);
                    Pump();
                    var anfang = Plaetze(ansicht);

                    // In Lösungsfolge gelesen steht jedes Element auf dem Feld, auf dem in der Mischung das vierte, zweite ... stand.
                    var ziel = Richtig.Select((text, i) => (text, Platz: alt[Gemischt[i]])).ToDictionary(p => p.text, p => p.Platz);

                    Vergleiche(bewegt && !spielleitung ? alt : ziel, anfang, "am Anfang");

                    var bis = DateTime.UtcNow.AddSeconds(5);

                    while (DateTime.UtcNow < bis && !Gleich(ziel, Plaetze(ansicht)))
                    {
                        Thread.Sleep(20);
                        Pump();
                    }

                    Vergleiche(ziel, Plaetze(ansicht), "am Ende");
                }
                finally
                {
                    fenster.Close();
                    (Bewegung.Aktiv, Bewegung.Schema) = (vorher, schema);
                }
            });

        /// <summary>Taste und Schild passen auch in niedrige Kacheln: viele Elemente, dazu ein Text am Ende.</summary>
        [TestMethod]
        [DataRow(5, true)]
        [DataRow(8, false)]
        [DataRow(8, true)]
        public void KeyAndBadgeAreNeverCutOff(int anzahl, bool mitText)
            => UiTestHost.Run(() =>
            {
                var frage = Factory.CreateNewQuestion(QuestionType.Ordering);
                frage.Id = Guid.NewGuid();

                for (var i = 0; i < anzahl; i++)
                    frage.Steps.Add(new QuestionStepResource { Id = Guid.NewGuid(), SequenceNumber = i + 1, StepText = $"Element {i}", SolutionNumber = i + 1 });

                if (mitText)
                    frage.Steps.Add(new QuestionStepResource { Id = Guid.NewGuid(), SequenceNumber = 90, StepText = "Darum.", IsFinish = true });

                var ansicht = new MultipleChoiceStepView { DataContext = Kontext(frage, amAbschluss: true) };

                // Die Buehne ist 900 hoch, die Kopfzeile mit zweizeiliger Frage nimmt davon rund 190.
                ansicht.Measure(new Size(1600, 710));
                ansicht.Arrange(new Rect(0, 0, 1600, 710));
                ansicht.UpdateLayout();

                var kacheln = Kacheln(ansicht).ToArray();
                Assert.AreEqual(anzahl, kacheln.Length);

                foreach (var kachel in kacheln)
                {
                    var teile = Nachfahren<Border>(kachel).Where(b => b.IsVisible || b.ActualHeight > 0).ToArray();
                    Assert.AreEqual(2, teile.Length, "Taste oder Schild fehlt.");

                    foreach (var teil in teile)
                    {
                        var platz = teil.TransformToAncestor(kachel).TransformBounds(new Rect(teil.RenderSize));
                        Assert.IsTrue(platz.Top >= kachel.Padding.Top - 0.5 && platz.Bottom <= kachel.ActualHeight - kachel.Padding.Bottom + 0.5,
                            $"Angeschnitten: {platz} in einer Kachel von {kachel.ActualHeight:0}");
                    }
                }
            });

        [TestMethod]
        public void NoStyleHoldsUpTheGameWhileTheTilesWander()
            => Assert.IsTrue(Enum.GetValues<AnimationScheme>()
                .All(s => Bewegung.WandernWarten + Bewegungsablauf.Zu(s).WanderDauer <= TimeSpan.FromSeconds(2)));

        private static QuestionStepViewContext Kontext(
            QuestionType typ, bool amAbschluss, bool spielleitung = false, string? ohnePlatz = null)
        {
            var frage = Factory.CreateNewQuestion(typ);
            frage.Id = Guid.NewGuid();
            frage.UseRandomSequenceOnNoneFinishSteps = false; // die Mischung steht hier fest

            for (var i = 0; i < Gemischt.Length; i++)
                frage.Steps.Add(new QuestionStepResource
                {
                    Id = Guid.NewGuid(),
                    SequenceNumber = (i + 1) * 10,
                    StepText = Gemischt[i],
                    SolutionNumber = Gemischt[i] == ohnePlatz ? 0 : Array.IndexOf(Richtig, Gemischt[i]) + 1,
                });

            return Kontext(frage, amAbschluss, spielleitung);
        }

        private static QuestionStepViewContext Kontext(QuestionBase frage, bool amAbschluss, bool spielleitung = false)
        {
            frage.CalculateOrderdSteps();

            return new QuestionStepViewContext
            {
                Owner = new TestableCurrentQuestionViewModel
                {
                    Coordinate = new GameGridCoordinate { Id = Guid.NewGuid(), QuestionBaseId = frage.Id, QuestionBase = frage },
                },
                IsMasterView = spielleitung,
                DisplayLayoutMode = frage.StepDisplayLayoutMode,
                Step = amAbschluss ? frage.OrderedSteps.Last() : frage.OrderedSteps[^2],
            };
        }

        private static string[] Texte(QuestionStepViewContext kontext) => [.. kontext.DisplaySteps.Select(d => d.DisplayText)];

        /// <summary>Wo jede Kachel gerade gezeichnet wird, samt laufender Bewegung.</summary>
        private static Dictionary<string, Point> Plaetze(FrameworkElement ansicht)
            => Kacheln(ansicht).ToDictionary(b => ((StepDisplayItem)b.DataContext).DisplayText, b => b.TranslatePoint(new Point(), ansicht));

        private static IEnumerable<Border> Kacheln(FrameworkElement ansicht)
            => Nachfahren<Border>(ansicht)
                .Where(b => b.DataContext is StepDisplayItem && VisualTreeHelper.GetParent(b) is ContentPresenter { Content: StepDisplayItem });

        private static bool Gleich(Dictionary<string, Point> soll, Dictionary<string, Point> ist)
            => soll.Count == ist.Count && soll.All(p => (p.Value - ist[p.Key]).Length < 1);

        private static void Vergleiche(Dictionary<string, Point> soll, Dictionary<string, Point> ist, string wann)
            => Assert.IsTrue(Gleich(soll, ist), $"Falscher Platz {wann}: soll {Liste(soll)}, ist {Liste(ist)}");

        private static string Liste(Dictionary<string, Point> plaetze) => string.Join(" ", plaetze.Select(p => $"{p.Key}={p.Value:0}"));

        private static void Pump() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);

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
