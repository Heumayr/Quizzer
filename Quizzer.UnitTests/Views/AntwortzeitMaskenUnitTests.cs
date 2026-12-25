using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.UnitTests.Views.QuestionTypes;
using Quizzer.Views;
using System.Windows;

namespace Quizzer.UnitTests.Views
{
    /// <summary>Antwortzeit und Medienausschnitt in den Masken (M52): was man eintippt, bleibt - und nur, was gilt.</summary>
    [TestClass]
    public class AntwortzeitMaskenUnitTests
    {
        [TestMethod]
        public async Task TheGameKeepsItsAnswerTime()
        {
            UserPrompt.Current = new RecordingUserPrompt(answer: true);
            await using var world = await TestGameBuilder.CreateAsync(normalStepCount: 1, playerCount: 2);

            try
            {
                var vm = new EditGameViewModel();
                await vm.LoadModel(world.Game.Id);
                vm.AnswerSeconds = 700;
                Assert.AreEqual(600, vm.AnswerSeconds);
                vm.AnswerSeconds = 25;
                await vm.VMSaveAsync();

                var gelesen = new EditGameViewModel();
                await gelesen.LoadModel(world.Game.Id);
                Assert.AreEqual(25, gelesen.AnswerSeconds, "Die Antwortzeit ging beim Speichern verloren.");
            }
            finally
            {
                UserPrompt.Reset();
            }
        }

        [TestMethod]
        public void AnEmptyFieldMeansLikeTheGameAndNonsenseChangesNothing()
        {
            var vm = ZeileneditorUnitTests.Mit(QuestionType.Default);
            var maske = vm.Antwortzeit;

            maske.Text = "45";
            Assert.AreEqual(45, vm.Question!.AnswerSeconds);

            foreach (var unsinn in new[] { "601", "-1", "bald" })
            {
                maske.Text = unsinn;
                Assert.AreEqual(45, vm.Question.AnswerSeconds, $"„{unsinn}“ hat die Zeit verstellt.");
            }

            maske.Text = "0";
            Assert.AreEqual(0, vm.Question.AnswerSeconds);
            maske.Text = " ";
            Assert.IsNull(vm.Question.AnswerSeconds);

            Assert.AreEqual(Visibility.Visible, maske.Visibility);
            Assert.AreEqual(Visibility.Collapsed, ZeileneditorUnitTests.Mit(QuestionType.Minigame).Antwortzeit.Visibility);
        }

        /// <summary>Anfang und Ende gehören zur Datei: ohne sie blieben sie an der nächsten hängen.</summary>
        [TestMethod]
        public void RemovingTheMediumForgetsStartAndEnd()
        {
            var editor = ZeileneditorUnitTests.Mit(QuestionType.Properties).Zeileneditor!;
            var zeile = editor.Zeilen[0];
            zeile.Schritt.ResourceFileName = "lied.mp3";
            zeile.Schritt.ResourceTyp = ResourceType.Audio;
            zeile.Ausschnitt.Von = "0:10";
            zeile.Ausschnitt.Bis = "0:20";

            editor.RemoveMediaCommand.Execute(zeile);

            Assert.AreEqual((0, 0), (zeile.Schritt.MediaStartMs, zeile.Schritt.MediaEndMs));
        }

        /// <summary>Ein Ende vor dem Anfang steht sofort als Beanstandung da, nicht erst nach einer anderen Eingabe.</summary>
        [TestMethod]
        public void AnEndBeforeTheStartIsReportedAtOnce()
        {
            var vm = ZeileneditorUnitTests.Mit(QuestionType.Properties);
            var zeile = vm.Zeileneditor!.Zeilen[0];
            zeile.Text = "Hinweis";
            zeile.Schritt.ResourceFileName = "lied.mp3";
            zeile.Schritt.ResourceTyp = ResourceType.Audio;
            zeile.Ausschnitt.Von = "0:30";
            Assert.IsFalse(vm.Issues.Any(i => i.Code == DataModels.Questions.QuestionValidator.MediaEndBeforeStart));

            zeile.Ausschnitt.Bis = "0:20";

            Assert.IsTrue(vm.Issues.Any(i => i.Code == DataModels.Questions.QuestionValidator.MediaEndBeforeStart));
        }
    }
}
