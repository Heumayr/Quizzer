using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Base;
using Quizzer.Views.GameViews;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>Die Ablaufleiste des Fragefensters (M44): Stand, Lösung und der Sprung per Doppelklick.</summary>
    [TestClass]
    public class AblaufleisteUnitTests
    {
        [TestInitialize]
        public void SetUp() => UserPrompt.Current = new RecordingUserPrompt(answer: true);

        [TestCleanup]
        public void TearDown() => UserPrompt.Reset();

        /// <summary>Start, Frage, zwei Hinweise, Abschluss - Start und Frage ergänzt das Modell.</summary>
        private static TestableCurrentQuestionViewModel Baue()
        {
            var frage = new DefaultQuestion { Id = Guid.NewGuid(), QuestionText = "Welches Tier?" };

            frage.Steps.Add(new QuestionStepResource { Id = Guid.NewGuid(), StepText = "Es ist groß.", SequenceNumber = 10 });
            frage.Steps.Add(new QuestionStepResource { Id = Guid.NewGuid(), StepText = "Es ist grau.", SequenceNumber = 20 });
            frage.Steps.Add(new QuestionStepResource
            {
                Id = Guid.NewGuid(), StepText = "Der Elefant", SequenceNumber = 30, IsFinish = true, IsResult = true,
            });
            frage.CalculateOrderdSteps();

            return new TestableCurrentQuestionViewModel
            {
                Coordinate = new GameGridCoordinate { Id = Guid.NewGuid(), QuestionBaseId = frage.Id, QuestionBase = frage },
            };
        }

        [TestMethod]
        public async Task ExactlyTheStepOnTheBeamerIsMarked()
        {
            var vm = Baue();

            Assert.IsFalse(vm.StepChips.Any(c => c.IsCurrent || c.IsShown), "Vor dem Start ist nichts gezeigt.");

            await vm.StartStepCommnad!.ExecuteAsync(null);
            await vm.NextStepCommnad!.ExecuteAsync(null);
            await vm.NextStepCommnad!.ExecuteAsync(null);

            CollectionAssert.AreEqual(
                new[] { true, true, false, false, false }, vm.StepChips.Select(c => c.IsShown).ToArray());
            Assert.AreEqual(2, vm.StepChips.ToList().FindIndex(c => c.IsCurrent));
            Assert.AreEqual(1, vm.StepChips.Count(c => c.IsCurrent));
            Assert.AreEqual("Schritt 3 von 5", vm.StepCounterText);
            StringAssert.StartsWith(vm.StepChips[2].Title, "▶");
            StringAssert.EndsWith(vm.StepChips[4].Title, "✓");
        }

        /// <summary>Die leere Vorschau sagt, was der Beamer zeigt - und schweigt, sobald ein Hinweis steht.</summary>
        [TestMethod]
        public async Task TheEmptyPreviewSaysWhatThePlayersSee()
        {
            var vm = Baue();

            await vm.StartStepCommnad!.ExecuteAsync(null);
            StringAssert.Contains(vm.EmptyPreviewText, "Fragenart");

            await vm.NextStepCommnad!.ExecuteAsync(null);
            StringAssert.Contains(vm.EmptyPreviewText, "die Frage");

            await vm.NextStepCommnad!.ExecuteAsync(null);
            Assert.AreEqual(string.Empty, vm.EmptyPreviewText);
            Assert.AreEqual("nur bei dir", vm.NextHintText);

            await vm.NextStepCommnad!.ExecuteAsync(null);
            Assert.AreEqual("Achtung: Abschluss", vm.NextHintText);
        }

        [TestMethod]
        public async Task ADoubleClickJumpsToTheStep()
        {
            var vm = Baue();
            await vm.StartStepCommnad!.ExecuteAsync(null);

            var ziel = vm.StepChips[3];
            await ((AsyncRelayCommand)ziel.OpenCommand!).ExecuteAsync(ziel.Step);

            Assert.AreSame(ziel.Step, vm.CurrentStep);
            Assert.AreSame(vm.QuestionOrderedSteps[4], vm.NextStep);
        }

        /// <summary>Die Leiste zeichnet neu, wenn weitergeschaltet wird - sonst bliebe die Marke stehen.</summary>
        [TestMethod]
        public async Task SteppingForwardAnnouncesTheBar()
        {
            var vm = Baue();
            var gemeldet = new List<string?>();
            vm.PropertyChanged += (_, e) => gemeldet.Add(e.PropertyName);

            await vm.StartStepCommnad!.ExecuteAsync(null);

            CollectionAssert.IsSubsetOf(
                new[] { nameof(vm.StepChips), nameof(vm.StepCounterText), nameof(vm.EmptyPreviewText), nameof(vm.NextHintText) },
                gemeldet);
        }
    }
}
