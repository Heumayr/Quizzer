using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Views.GameViews;
using System.Windows;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>M63: der Vorlesetext ist dem Beamer einen Schritt voraus, der Hinweis daneben nennt, was dort gerade steht.</summary>
    [TestClass]
    public class VorlesetextUnitTests
    {
        [TestInitialize]
        public void SetUp() => UserPrompt.Current = new RecordingUserPrompt(answer: true);

        [TestCleanup]
        public void TearDown() => UserPrompt.Reset();

        private static TestableCurrentQuestionViewModel Baue(QuestionBase frage, params QuestionStepResource[] schritte)
        {
            frage.Id = Guid.NewGuid();
            frage.QuestionText = "Was ist die Hauptstadt?";
            frage.UseRandomSequenceOnNoneFinishSteps = false;

            for (var i = 0; i < schritte.Length; i++)
            {
                schritte[i].Id = Guid.NewGuid();
                schritte[i].SequenceNumber = i * 10;
                frage.Steps.Add(schritte[i]);
            }

            frage.CalculateOrderdSteps();

            return new TestableCurrentQuestionViewModel
            {
                Coordinate = new GameGridCoordinate { Id = Guid.NewGuid(), QuestionBaseId = frage.Id, QuestionBase = frage },
            };
        }

        private static QuestionStepResource Text(string text, bool richtig = false) => new() { StepText = text, IsResult = richtig };

        private static QuestionStepResource Abschluss(string text) => new() { StepText = text, IsFinish = true, IsResult = true };

        private static Task Weiter(CurrentQuestionViewModel vm) => vm.NextStepCommnad!.ExecuteAsync(null);

        [TestMethod]
        public async Task TheTextIsAlwaysOneStepAheadOfTheBeamer()
        {
            var vm = Baue(new MultipleChoiceQuestion(), Text("Graz"), Text("Wien", richtig: true), Abschluss("Es ist Wien"));

            await vm.StartStepCommnad!.ExecuteAsync(null);
            Assert.AreEqual("Multiple Choice", vm.Vorlesen.Kopf);
            Assert.AreEqual("Was ist die Hauptstadt?", vm.Vorlesen.Text);
            Assert.AreEqual("Die Mitspieler sehen nur die Fragenart.", vm.Vorlesen.MitspielerSehen);
            Assert.AreEqual(Visibility.Visible, vm.Vorlesen.GrossVisibility);

            await Weiter(vm);
            Assert.AreEqual("Antwort A", vm.Vorlesen.Kopf);
            Assert.AreEqual("Graz", vm.Vorlesen.Text);
            Assert.AreEqual("Die Mitspieler sehen jetzt die Frage.", vm.Vorlesen.MitspielerSehen);
            Assert.AreEqual(Visibility.Visible, vm.Vorlesen.GrossVisibility);

            await Weiter(vm);
            Assert.AreEqual("Antwort B: Wien", vm.Vorlesen.Leistentext, "Die richtige Antwort wird vorgelesen wie jede andere.");
            Assert.AreEqual("Die Mitspieler sehen Antwort A.", vm.Vorlesen.MitspielerSehen);
            Assert.AreEqual(Visibility.Collapsed, vm.Vorlesen.GrossVisibility, "Die Vorschau hat etwas zu zeigen und darf nicht verdeckt sein.");
            Assert.AreEqual(Visibility.Visible, vm.Vorlesen.LeisteVisibility);

            await Weiter(vm);
            Assert.AreEqual(string.Empty, vm.Vorlesen.Text);
            StringAssert.Contains(vm.Vorlesen.Leistentext, "Enter zeigt die Auflösung");
            Assert.AreEqual("Die Mitspieler sehen die Antworten A und B.", vm.Vorlesen.MitspielerSehen);

            await Weiter(vm);
            Assert.AreEqual("Die Mitspieler sehen die Auflösung.", vm.Vorlesen.MitspielerSehen);
            Assert.AreEqual(Visibility.Collapsed, vm.Vorlesen.LeisteVisibility);
        }

        /// <summary>Außerhalb einer Auswahl ist ein Schritt mit Haken selbst die Lösung.</summary>
        [TestMethod]
        public async Task TheSolutionIsNeverOfferedForReadingAloud()
        {
            var vm = Baue(new DefaultQuestion(), Text("Liegt an der Donau"), Text("GEHEIM", richtig: true), Abschluss("GEHEIM"));

            await vm.StartStepCommnad!.ExecuteAsync(null);

            while (vm.CurrentStep?.IsFinish != true)
            {
                StringAssert.DoesNotMatch(vm.Vorlesen.Leistentext, new("GEHEIM"));
                await Weiter(vm);
            }
        }

        [TestMethod]
        public async Task AnEstimateHasNothingToReadBetweenQuestionAndAnswer()
        {
            var vm = Baue(new AppreciateQestion());

            await vm.StartStepCommnad!.ExecuteAsync(null);
            Assert.AreEqual("Was ist die Hauptstadt?", vm.Vorlesen.Text);

            await Weiter(vm);
            Assert.AreEqual(string.Empty, vm.Vorlesen.Text);
            StringAssert.Contains(vm.Vorlesen.Leistentext, "Auflösung");
        }

        /// <summary>Die Begriffe stehen am Beamer mit dem ersten Gegenstück da - also gehören sie davor vorgelesen.</summary>
        [TestMethod]
        public async Task MatchingReadsTheTermsBeforeTheFirstCounterpart()
        {
            var vm = Baue(new MatchingQuestion(),
                new QuestionStepResource { StepText = "Wien", PartnerText = "Österreich", SolutionNumber = 1 },
                new QuestionStepResource { StepText = "Rom", PartnerText = "Italien", SolutionNumber = 2 });

            await vm.StartStepCommnad!.ExecuteAsync(null);
            await Weiter(vm);

            StringAssert.Contains(vm.Vorlesen.Text, "1 Österreich, 2 Italien");
            StringAssert.Contains(vm.Vorlesen.Text, "Gegenstück A: Wien");
        }

        /// <summary>Beim Mehrheitsspiel kommen Regel und erste Antwort zugleich - keine von beiden darf untergehen.</summary>
        [TestMethod]
        public async Task AMinigameReadsItsRulesAndTheFirstOption()
        {
            var vm = Baue(new MinigameQuestion { Kind = MinigameKind.Majority }, Text("Pizza"), Text("Pasta"));

            await vm.StartStepCommnad!.ExecuteAsync(null);
            await Weiter(vm);

            Assert.AreEqual("Regeln", vm.Vorlesen.Kopf);
            StringAssert.Contains(vm.Vorlesen.Text, "Antwort A: Pizza");
            Assert.AreEqual(Visibility.Visible, vm.Vorlesen.GrossVisibility, "Am Beamer steht noch nichts, die große Karte wäre leer.");

            await Weiter(vm);
            Assert.AreEqual("Pasta", vm.Vorlesen.Text);
        }

        /// <summary>Eine Reaktion hat keine Zeilen - Name, Regeln und Tafel kommen trotzdem der Reihe nach.</summary>
        [TestMethod]
        public async Task AMinigameWithoutLinesStillShowsItsNameFirst()
        {
            var vm = Baue(new MinigameQuestion { Kind = MinigameKind.Reaction });

            await vm.StartStepCommnad!.ExecuteAsync(null);
            Assert.IsTrue(vm.CurrentStep?.IsStart, "Der Beamer bleibt beim Öffnen leer.");
            StringAssert.Contains(vm.Vorlesen.Kopf, "Reaktion");
            Assert.AreEqual("Die Mitspieler sehen nur die Fragenart.", vm.Vorlesen.MitspielerSehen);

            await Weiter(vm);
            Assert.AreEqual("Regeln", vm.Vorlesen.Kopf);
            Assert.AreEqual(Visibility.Collapsed, vm.Vorlesen.GrossVisibility, "Die Tafel des Minispiels darf nicht verdeckt sein.");

            await Weiter(vm);
            Assert.AreEqual("Die Mitspieler sehen das Minispiel.", vm.Vorlesen.MitspielerSehen);
            Assert.AreEqual(0, vm.Question!.Steps.Count, "Die ergänzten Bildschirme gehören nicht in die gespeicherten Schritte.");
        }

        /// <summary>M82: „Weiter“ zeigte den geheimen Begriff des Hochstaplers groß am Beamer.</summary>
        [TestMethod]
        public async Task TheSecretWordOfAMinigameIsNeitherShownNorReadOut()
        {
            var vm = Baue(new MinigameQuestion { Kind = MinigameKind.Impostor }, Text("Leuchtturm"), Text("Eisbär"));

            await vm.StartStepCommnad!.ExecuteAsync(null);

            for (var i = 0; i < 6; i++)
            {
                Assert.AreNotEqual("Leuchtturm", vm.CurrentStepContext.Step?.StepText, "Der Begriff steht am Beamer.");
                Assert.AreNotEqual("Leuchtturm", vm.NextStepContext.Step?.StepText);
                Assert.IsFalse(vm.Vorlesen.Leistentext.Contains("Leuchtturm") || vm.Vorlesen.Text.Contains("Leuchtturm"), "Der Begriff wird vorgelesen.");

                await Weiter(vm);
            }

            Assert.IsTrue(vm.CurrentStep?.IsFinish, "Nach Name, Regeln und Tafel ist Schluss.");
        }

        [TestMethod]
        public async Task AnAnswerWithOnlyAPictureIsNamed()
        {
            var vm = Baue(new MultipleChoiceQuestion(),
                new QuestionStepResource { ResourceTyp = ResourceType.Image, ResourceFileName = "x.png" }, Text("Wien", richtig: true));

            await vm.StartStepCommnad!.ExecuteAsync(null);
            await Weiter(vm);

            StringAssert.Contains(vm.Vorlesen.Leistentext, "Antwort A (Bild)");
        }

        /// <summary>Während der Vorphase steht am Beamer die Regel; schließt sie, ist ohne Schrittwechsel die Frage dran.</summary>
        [TestMethod]
        public async Task ThePrePhaseIsReadBeforeTheQuestion()
        {
            var vm = Baue(new DefaultQuestion(), Text("Hinweis"));
            await vm.StartStepCommnad!.ExecuteAsync(null);

            vm.Sonderregel.Zeige("Einsatz", "Jeder setzt Punkte.", string.Empty, vorphaseLaeuft: true);
            Assert.AreEqual("Jeder setzt Punkte.", vm.Vorlesen.Text);
            Assert.AreEqual("Die Mitspieler sehen die Regel.", vm.Vorlesen.MitspielerSehen);

            var gemeldet = new List<string?>();
            vm.Vorlesen.PropertyChanged += (_, e) => gemeldet.Add(e.PropertyName);
            vm.Sonderregel.Zeige("Einsatz", "Jeder setzt Punkte.", string.Empty, vorphaseLaeuft: false);

            Assert.AreEqual("Was ist die Hauptstadt?", vm.Vorlesen.Text);
            CollectionAssert.Contains(gemeldet, nameof(vm.Vorlesen.Text));
        }

        /// <summary>Beim Öffnen steht die Fragenart schon am Beamer - das erste Enter gibt die Frage frei.</summary>
        [TestMethod]
        public async Task OpeningTheQuestionShowsItsTypeAndTheFirstEnterTheQuestion()
        {
            await using var welt = await TestGameBuilder.CreateAsync(normalStepCount: 2);
            var vm = new TestableCurrentQuestionViewModel { Coordinate = welt.Coordinate };

            await vm.LoadForTestAsync();
            Assert.IsTrue(vm.CurrentStep?.IsStart);
            Assert.IsTrue(vm.NextStep?.IsQuestionOnly);

            await Weiter(vm);
            Assert.IsTrue(vm.CurrentStep?.IsQuestionOnly);
            Assert.AreEqual("Hinweis 1", vm.NextStep?.Designation);
            TestEnvironment.ThrowIfAnythingWasSwallowed();
        }
    }
}
