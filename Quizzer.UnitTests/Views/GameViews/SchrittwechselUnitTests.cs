using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.Base.Beamer;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Helpers;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.Views.GameViews;
using Quizzer.Views.GameViews.QuestionViews;
using Quizzer.Views.QuestionTypes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>Übergänge zwischen den Schritten: welcher wann läuft, und dass keiner etwas verrät oder aufhält.</summary>
    [TestClass]
    public class SchrittwechselUnitTests
    {
        private const string Fragetext = "Welches Tier ist gesucht?";

        /// <summary>Laesst Auslegen, Laden und Entladen zu Ende laufen.</summary>
        private static void Pump() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);

        private static QuestionBase Frage(QuestionType typ, string abschluss = "Der Elefant")
        {
            var frage = Factory.CreateNewQuestion(typ);
            frage.Id = Guid.NewGuid();
            frage.QuestionText = Fragetext;

            foreach (var (text, i) in new[] { "Eins", "Zwei", "Drei" }.Select((t, i) => (t, i)))
                frage.Steps.Add(new QuestionStepResource { Id = Guid.NewGuid(), SequenceNumber = (i + 1) * 10, StepText = text });

            frage.Steps.Add(new QuestionStepResource { Id = Guid.NewGuid(), SequenceNumber = 90, StepText = abschluss, IsFinish = true });

            return frage;
        }

        /// <summary>Die Übergänge beim Durchklicken: Fragenart, Frage, drei Schritte, Abschluss.</summary>
        private static SchrittwechselArt[] Verlauf(QuestionBase frage)
        {
            var arten = new List<SchrittwechselArt>();
            var vm = new QuestionPreviewViewModel();
            vm.SetQuestion(frage);
            vm.Beamer.SchrittWechselt += (alt, neu) => arten.Add(Schrittwechsel.Art(alt, neu));

            while (vm.CanNext)
                vm.NextCommand.Execute(null);

            return [.. arten];
        }

        [TestMethod]
        public void EveryQuestionTypeGetsTheTransitionThatFits()
            => UiTestHost.Run(() =>
            {
                const SchrittwechselArt B = SchrittwechselArt.Blaettern, F = SchrittwechselArt.FrageNachOben,
                    K = SchrittwechselArt.Keiner, U = SchrittwechselArt.Ueberblenden;

                CollectionAssert.AreEqual(new[] { B, F, B, B, B }, Verlauf(Frage(QuestionType.Default)), "Standardfrage");
                CollectionAssert.AreEqual(new[] { B, F, K, K, U }, Verlauf(Frage(QuestionType.Properties)), "Eigenschaftsfrage");
                CollectionAssert.AreEqual(new[] { B, F, K, K, U }, Verlauf(Frage(QuestionType.MultipleChoice)), "Abschlusstext nimmt Platz");
                CollectionAssert.AreEqual(new[] { B, F, K, K, K }, Verlauf(Frage(QuestionType.MultipleChoice, abschluss: "")), "nur Kacheln");
            });

        [TestMethod]
        public void SteppingBackRunsTheOtherWay()
            => UiTestHost.Run(() =>
            {
                var richtungen = new List<int>();
                var vm = new QuestionPreviewViewModel();
                vm.SetQuestion(Frage(QuestionType.Default));
                vm.Beamer.SchrittWechselt += (alt, neu) => richtungen.Add(Schrittwechsel.Richtung(alt!, neu!));

                vm.NextCommand.Execute(null);
                vm.BackCommand.Execute(null);

                CollectionAssert.AreEqual(new[] { 1, -1 }, richtungen);
            });

        /// <summary>Eine Regel ohne Vorphase steht nur auf dem Startbildschirm - beim naechsten Schritt gehoert er der Frage (M82).</summary>
        [TestMethod]
        public void ARuleWithoutPrePhaseIsExplainedOnTheStartScreenOnly()
            => UiTestHost.Run(() =>
            {
                const string regeltext = "Wer richtig liegt, bekommt das Kopfgeld.";
                var vm = new QuestionPreviewViewModel();
                vm.SetQuestion(Frage(QuestionType.Default));
                vm.Beamer.ShowQuestionView = Visibility.Visible;
                var ansicht = new QuestionScreenView { DataContext = vm.Beamer };
                var fenster = new Window { Content = ansicht, Width = 960, Height = 540, ShowActivated = false };
                fenster.Show();

                try
                {
                    var regel = vm.Beamer.QuestionStepViewContext!.Sonderregel!;
                    regel.Zeige("Kopfgeld", regeltext, string.Empty, vorphaseLaeuft: false);
                    Pump();
                    Assert.IsFalse(Lesbar(ansicht).Contains(regeltext), "Eine Regel mit Vorphase stuende noch einmal da.");

                    regel.ErklaereAmStart();
                    Pump();
                    CollectionAssert.Contains(Lesbar(ansicht).ToArray(), regeltext, "Der Beamer erklaert die Regel nicht.");

                    vm.NextCommand.Execute(null);
                    Pump();
                    Assert.IsFalse(Lesbar(ansicht).Contains(regeltext), "Die Regel verdeckt die Frage.");
                    CollectionAssert.Contains(Lesbar(ansicht).ToArray(), Fragetext);
                }
                finally
                {
                    fenster.Close();
                }
            });

        /// <summary>Hinweis und Auflösung einer Regel stehen neben der Frage, nicht auf ihr - sie verdeckten sonst Antworten (M82).</summary>
        [TestMethod]
        public void TheRuleNeverCoversTheQuestion()
            => UiTestHost.Run(() =>
            {
                var vm = new QuestionPreviewViewModel();
                vm.SetQuestion(Frage(QuestionType.MultipleChoice));
                vm.Beamer.ShowQuestionView = Visibility.Visible;
                var ansicht = new QuestionScreenView { DataContext = vm.Beamer };
                var fenster = new Window { Content = ansicht, Width = 960, Height = 540, ShowActivated = false };
                fenster.Show();

                try
                {
                    while (vm.CanNext)
                        vm.NextCommand.Execute(null);

                    var regel = vm.Beamer.QuestionStepViewContext!.Sonderregel!;
                    regel.Zeige("Team-Abstimmung", "Die Mehrheit gilt.", string.Empty, vorphaseLaeuft: false, hinweis: "Jeder stimmt für sich");
                    regel.ZeigeAufloesung(["Rot – C (1 von 2)", "Blau – C (1 von 1)", "Grün – D (1 von 1)"]);
                    Pump();

                    var hinweis = Platz(ansicht, "Regelhinweis");
                    var inhalt = Platz(ansicht, "Inhalt");
                    var aufloesung = Platz(ansicht, "Regelaufloesung");

                    Assert.IsTrue(hinweis.Height > 10 && aufloesung.Height > 30 && inhalt.Height > 100, $"Etwas fehlt: {hinweis} / {inhalt} / {aufloesung}");
                    Assert.IsTrue(hinweis.Bottom <= inhalt.Top + 0.5, $"Der Hinweis verdeckt die Frage: {hinweis} / {inhalt}");
                    Assert.IsTrue(aufloesung.Top >= inhalt.Bottom - 0.5, $"Die Auflösung verdeckt die Antworten: {aufloesung} / {inhalt}");
                }
                finally
                {
                    fenster.Close();
                }
            });

        private static Rect Platz(QuestionScreenView ansicht, string name)
        {
            var teil = (FrameworkElement)ansicht.FindName(name);
            return new Rect(teil.TranslatePoint(new Point(), ansicht), teil.TranslatePoint(new Point(teil.ActualWidth, teil.ActualHeight), ansicht));
        }

        /// <summary>
        /// <b>Auf dem Startbildschirm ist kein Fragetext lesbar</b> (Nutzerwort 2026-09-06) - auch keiner, der unter einer Karte
        /// liegt oder gerade verblasst. Und schnelles Durchklicken landet auf dem letzten Schritt, ohne dass etwas liegen bleibt.
        /// </summary>
        [TestMethod]
        public void TransitionsNeitherRevealTheQuestionNorLeaveAnythingBehind()
            => UiTestHost.Run(() =>
            {
                var vorher = Bewegung.Aktiv;
                Bewegung.Aktiv = true;

                var vm = new QuestionPreviewViewModel();
                vm.SetQuestion(Frage(QuestionType.Default));
                vm.Beamer.ShowQuestionView = Visibility.Visible;
                var ansicht = new QuestionScreenView { DataContext = vm.Beamer };
                var fenster = new Window { Content = ansicht, Width = 960, Height = 540, ShowActivated = false };
                fenster.Show();

                try
                {
                    Pump();
                    Assert.IsFalse(Lesbar(ansicht).Contains(Fragetext), "Der Fragetext steht schon auf dem Startbildschirm.");

                    while (vm.CanNext)
                        vm.NextCommand.Execute(null);

                    Pump();
                    CollectionAssert.IsSubsetOf(new[] { Fragetext, "Der Elefant" }, Lesbar(ansicht).ToArray());

                    var abgang = (Canvas)ansicht.FindName("Abgang");
                    Assert.IsTrue(abgang.Children.Count <= 1, "Alte Schritte stapeln sich.");

                    var bis = DateTime.UtcNow.AddSeconds(5);

                    while (abgang.Children.Count > 0 && DateTime.UtcNow < bis)
                    {
                        Thread.Sleep(20);
                        Pump();
                    }

                    Assert.AreEqual(0, abgang.Children.Count, "Das Bild des alten Schritts bleibt liegen.");
                }
                finally
                {
                    fenster.Close();
                    Bewegung.Aktiv = vorher;
                }
            });

        [TestMethod]
        public void EveryAnimationStyleHasItsOwnTransition()
        {
            var ablaeufe = Enum.GetValues<AnimationScheme>().Select(Schrittablauf.Zu).ToArray();

            Assert.AreEqual(ablaeufe.Length, ablaeufe.Distinct().Count(), "Zwei Stile blättern gleich.");
            Assert.IsTrue(ablaeufe.All(a => a.GroesseKommen <= 1.12), "Zu großer Auftritt ragt aus dem Bild.");
            Assert.IsTrue(ablaeufe.All(a => a.Warten + a.Kommen <= TimeSpan.FromSeconds(1.1)), "Der Übergang hält das Spiel auf.");
        }

        private static IEnumerable<string> Lesbar(DependencyObject wurzel)
        {
            if (wurzel is UIElement { IsVisible: false })
                yield break;

            if (wurzel is TextBlock { Text.Length: > 0 } text)
                yield return text.Text;

            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(wurzel); i++)
                foreach (var tiefer in Lesbar(VisualTreeHelper.GetChild(wurzel, i)))
                    yield return tiefer;
        }
    }
}
