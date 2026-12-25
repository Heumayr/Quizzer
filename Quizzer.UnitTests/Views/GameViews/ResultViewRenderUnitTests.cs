using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.Views.GameViews;
using Quizzer.Views.GameViews.QuestionViews.Typed;
using Quizzer.Views.GameViews.Spielerkarte;
using Quizzer.Views.GameViews.Sub;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>
    /// Baut die Ansichten des Spielablaufs wirklich auf. Ein gruener Build sagt nur, dass das
    /// XAML uebersetzt - eine Bindung ins Leere oder eine fehlende Ressource zeigt sich erst
    /// beim Aufbau.
    /// </summary>
    [TestClass]
    public class ResultViewRenderUnitTests
    {
        /// <summary>
        /// Fuehrt die Arbeit auf dem gemeinsamen Oberflaechen-Thread aus.
        /// <para>
        /// Frueher legte diese Klasse einen eigenen STA-Thread an und fuhr dessen Dispatcher
        /// am Ende herunter. <c>Application.Current</c> ist prozessweit - danach fand keine
        /// spaetere Klasse mehr einen lebenden Dispatcher. Einzelheiten in
        /// <see cref="UiTestHost"/>.
        /// </para>
        /// </summary>
        private static void OnUiThread(Action action) => UiTestHost.Run(action);

        private static void Build(FrameworkElement element)
        {
            element.Measure(new Size(800, 600));
            element.Arrange(new Rect(0, 0, 800, 600));
            element.UpdateLayout();
        }

        [TestMethod]
        public void ThePlayerTileBuildsWithAGuess()
        {
            OnUiThread(() =>
            {
                var player = new Player { Id = Guid.NewGuid(), Designation = "Anna" };
                var context = new PlayerResultContext
                {
                    Player = player,
                    Result = new QuestionResult { Id = Guid.NewGuid(), PlayerId = player.Id },
                };

                context.InputResult = new LocalBuzzer.Service.Base.States.BuzzerInputState.InputResult
                {
                    PlayerId = player.Id,
                    Player = player,
                    Value = "3750",
                };

                var view = new UcPlayerResultView { DataContext = context };
                Build(view);

                Assert.AreEqual(Visibility.Visible, context.Schaetztipp.Sichtbarkeit);
            });
        }

        /// <summary>
        /// Tasten, Satz und Schätztipp kommen auf der Karte an. Die Karte entsteht erst mit Daten - der Aufbau aller Fenster
        /// sieht sie nicht, und ein falscher Bindungspfad bliebe dort still (AP11).
        /// </summary>
        [TestMethod]
        public void ThePlayerTileShowsKeysSentenceAndGuessWithoutDeadBindings()
        {
            OnUiThread(() =>
            {
                using var wache = new BindingErrorWatch();

                var player = new Player { Id = Guid.NewGuid(), Designation = "Anna" };
                var context = new PlayerResultContext
                {
                    Player = player,
                    Result = new QuestionResult { Id = Guid.NewGuid(), PlayerId = player.Id },
                };
                var view = new UcPlayerResultView { DataContext = context };
                Build(view);

                // Erst nach dem Aufbau: so muss auch die Meldung der Änderung ankommen.
                context.InputResult = new LocalBuzzer.Service.Base.States.BuzzerInputState.InputResult { PlayerId = player.Id, Player = player, Value = "3750" };
                context.Antworten.Zeige([new Tastenantwort("B", "Wien", true)], Visibility.Visible, "1 von 4 Plätzen richtig");
                Build(view);

                var texte = SichtbareTexte(view).ToList();

                foreach (var erwartet in new[] { "B", "Wien", "1 von 4 Plätzen richtig", "3750" })
                    CollectionAssert.Contains(texte, erwartet, $"„{erwartet}“ fehlt auf der Karte. Sichtbar ist: " + string.Join(" | ", texte));

                Assert.AreEqual(0, wache.Errors.Count, "Bindungen der Karte greifen ins Leere: " + string.Join(" || ", wache.Errors));
            });
        }

        /// <summary>Ein Minispiel hat keine Tasten: sein Ergebnissatz muss trotzdem dastehen, ohne die Überschrift „Tastenwahl“.</summary>
        [TestMethod]
        public void ThePlayerTileShowsTheSentenceOfAMinigameWithoutKeys()
        {
            OnUiThread(() =>
            {
                var player = new Player { Id = Guid.NewGuid(), Designation = "Anna" };
                var context = new PlayerResultContext
                {
                    Player = player,
                    Result = new QuestionResult { Id = Guid.NewGuid(), PlayerId = player.Id },
                };
                var view = new UcPlayerResultView { DataContext = context };
                Build(view);
                CollectionAssert.DoesNotContain(SichtbareTexte(view).ToList(), "Tastenwahl");

                context.Minispiel.UebernimmVorschlag(null, "2 Siege – gewonnen");
                Build(view);

                var texte = SichtbareTexte(view).ToList();
                CollectionAssert.Contains(texte, "2 Siege – gewonnen", "Der Satz fehlt auf der Karte. Sichtbar ist: " + string.Join(" | ", texte));
                CollectionAssert.DoesNotContain(texte, "Tastenwahl");

                // Eine zurückgenommene Tastenabgabe darf keinen alten Satz stehen lassen.
                context.Antworten.Werte(null);
                Build(view);
                CollectionAssert.DoesNotContain(SichtbareTexte(view).ToList(), "2 Siege – gewonnen");
            });
        }

        private static IEnumerable<string> SichtbareTexte(DependencyObject element)
        {
            if (element is UIElement { Visibility: not Visibility.Visible })
                yield break;

            if (element is TextBlock { Text: var text })
                yield return text;

            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
                foreach (var tiefer in SichtbareTexte(VisualTreeHelper.GetChild(element, i)))
                    yield return tiefer;
        }

        [TestMethod]
        public void ThePlayerTileBuildsWithoutAGuess()
        {
            OnUiThread(() =>
            {
                var player = new Player { Id = Guid.NewGuid(), Designation = "Bert" };
                var context = new PlayerResultContext
                {
                    Player = player,
                    Result = new QuestionResult { Id = Guid.NewGuid(), PlayerId = player.Id },
                };

                var view = new UcPlayerResultView { DataContext = context };
                Build(view);

                Assert.AreEqual(Visibility.Collapsed, context.Schaetztipp.Sichtbarkeit,
                    "Ohne Tipp bleibt die Kachel so wie bei jeder anderen Frage.");
            });
        }

        [TestMethod]
        public void TheAppreciateStepViewBuilds()
        {
            OnUiThread(() =>
            {
                var question = new AppreciateQestion
                {
                    ValueKind = AppreciateValueKind.Length,
                    Unit = AppreciateUnit.Meter,
                    ExpectedValue = 3798,
                };

                var owner = new CurrentQuestionViewModel
                {
                    Coordinate = new GameGridCoordinate { QuestionBase = question },
                };

                var context = new Quizzer.Views.GameViews.QuestionViews.QuestionStepViewContext
                {
                    Owner = owner,
                    IsMasterView = true,
                    Step = new QuestionStepResource { Id = Guid.NewGuid(), StepText = "Wie hoch?" },
                };

                var view = new AppreciateStepView { DataContext = context };
                Build(view);

                StringAssert.Contains(context.AppreciateExpectedText, "3798");
            });
        }
    }
}
