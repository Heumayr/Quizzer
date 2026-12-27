using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.Views.GameViews;
using System.Windows;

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

            Assert.IsFalse(vm.Leiste.StepChips.Any(c => c.IsCurrent || c.IsShown), "Vor dem Start ist nichts gezeigt.");

            await vm.StartStepCommnad!.ExecuteAsync(null);
            await vm.NextStepCommnad!.ExecuteAsync(null);
            await vm.NextStepCommnad!.ExecuteAsync(null);

            CollectionAssert.AreEqual(
                new[] { true, true, false, false, false }, vm.Leiste.StepChips.Select(c => c.IsShown).ToArray());
            Assert.AreEqual(2, vm.Leiste.StepChips.ToList().FindIndex(c => c.IsCurrent));
            Assert.AreEqual(1, vm.Leiste.StepChips.Count(c => c.IsCurrent));
            Assert.AreEqual("Schritt 3 von 5", vm.Leiste.StepCounterText);
            StringAssert.StartsWith(vm.Leiste.StepChips[2].Title, "▶");
            StringAssert.EndsWith(vm.Leiste.StepChips[4].Title, "✓");
        }

        /// <summary>Neben „Als Nächstes“ steht, was der nächste Schritt den Mitspielern zeigt - gewarnt wird vor der Lösung.</summary>
        [TestMethod]
        public async Task TheNextHintWarnsBeforeTheAnswer()
        {
            var vm = Baue();

            await vm.StartStepCommnad!.ExecuteAsync(null);
            Assert.AreEqual("nur die Frage", vm.Leiste.NextHintText);

            await vm.NextStepCommnad!.ExecuteAsync(null);
            await vm.NextStepCommnad!.ExecuteAsync(null);
            Assert.AreEqual("nur bei dir", vm.Leiste.NextHintText);

            await vm.NextStepCommnad!.ExecuteAsync(null);
            Assert.AreEqual("Achtung: Abschluss", vm.Leiste.NextHintText);
        }

        [TestMethod]
        public async Task ADoubleClickJumpsToTheStep()
        {
            var vm = Baue();
            await vm.StartStepCommnad!.ExecuteAsync(null);

            var ziel = vm.Leiste.StepChips[3];
            await ((AsyncRelayCommand)ziel.OpenCommand!).ExecuteAsync(ziel.Step);

            Assert.AreSame(ziel.Step, vm.CurrentStep);
            Assert.AreSame(vm.QuestionOrderedSteps[4], vm.NextStep);
        }

        /// <summary>Ein Minispiel mit eigener Tafel braucht den Platz der beiden kleinen Karten, die sonst dieselbe Tafel zeigen (M82).</summary>
        [TestMethod]
        [DataRow(MinigameKind.Memory, Visibility.Collapsed, 2)]
        [DataRow(MinigameKind.Majority, Visibility.Visible, 1)]
        public void AMinigameBoardTakesTheWholeColumn(MinigameKind art, Visibility vorschau, int zeilen)
        {
            var frage = new MinigameQuestion { Id = Guid.NewGuid(), Kind = art };
            frage.CalculateOrderdSteps();

            var vm = new TestableCurrentQuestionViewModel
            {
                Coordinate = new GameGridCoordinate { Id = Guid.NewGuid(), QuestionBaseId = frage.Id, QuestionBase = frage },
            };

            Assert.AreEqual(vorschau, vm.Leiste.VorschauVisibility);
            Assert.AreEqual(zeilen, vm.Leiste.Hauptkartenzeilen);
            Assert.AreEqual(1, Baue().Leiste.Hauptkartenzeilen, "Eine gewöhnliche Frage behält ihre drei Karten.");
        }

        /// <summary>Die Leiste zeichnet neu, wenn weitergeschaltet wird - sonst bliebe die Marke stehen.</summary>
        [TestMethod]
        public async Task SteppingForwardAnnouncesTheBar()
        {
            var vm = Baue();
            var gemeldet = new List<string?>();
            vm.Leiste.PropertyChanged += (_, e) => gemeldet.Add(e.PropertyName);

            await vm.StartStepCommnad!.ExecuteAsync(null);

            CollectionAssert.IsSubsetOf(
                new[] { nameof(vm.Leiste.StepChips), nameof(vm.Leiste.StepCounterText), nameof(vm.Leiste.NextHintText) },
                gemeldet);
        }
    }
}
