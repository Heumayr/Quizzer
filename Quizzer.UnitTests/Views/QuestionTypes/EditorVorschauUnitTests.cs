using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.Views.QuestionTypes;
using System.Windows;

namespace Quizzer.UnitTests.Views.QuestionTypes
{
    /// <summary>
    /// „Vorschau …" zeigt, was in der Maske steht, nicht den gespeicherten Stand (M41, F5 und F6) -
    /// und das Medium am Abschluss (F7).
    /// </summary>
    [TestClass]
    public class EditorVorschauUnitTests
    {
        [TestCleanup]
        public void Cleanup() => EditQuestionViewModel.ResetPreviewHandler();

        [TestMethod]
        public void ThePreviewShowsWhatTheMaskHoldsWithoutSaving()
        {
            QuestionBase? gezeigt = null;
            EditQuestionViewModel.PreviewHandler = frage => gezeigt = frage;

            var vm = ZeileneditorUnitTests.Mit(QuestionType.Default);
            vm.Zeileneditor!.AddRowCommand.Execute(null);
            vm.Zeileneditor.Zeilen[0].Text = "Hinweis";
            vm.Zeileneditor.Start!.Text = "Vorlesen";
            vm.Zeileneditor.Abschluss!.Text = "Die Antwort";

            vm.PreviewCommand.Execute(null);

            Assert.IsNotNull(gezeigt);
            CollectionAssert.AreEqual(
                new[] { "Vorlesen", "Hinweis", "Die Antwort" },
                gezeigt.Steps.OrderBy(s => s.SequenceNumber).Select(s => s.StepText).ToArray());
            Assert.IsTrue(gezeigt.Steps.Single(s => s.StepText == "Vorlesen").IsStart);
            Assert.AreEqual(0, vm.Question!.Steps.Count, "Die Vorschau hat in die Frage geschrieben.");
        }

        /// <summary>Der Knopf steht nur, wo der Beamer das Medium am Abschluss auch zeigt.</summary>
        [TestMethod]
        [DataRow(QuestionType.Default, Visibility.Visible)]
        [DataRow(QuestionType.Properties, Visibility.Visible)]
        [DataRow(QuestionType.Appreciate, Visibility.Visible)]
        [DataRow(QuestionType.MultipleChoice, Visibility.Visible)]
        [DataRow(QuestionType.Minigame, Visibility.Collapsed)]
        [DataRow(QuestionType.Reveal, Visibility.Collapsed)]
        public void TheFinishOffersAMediumOnlyWhereItIsShown(QuestionType typ, Visibility erwartet)
            => Assert.AreEqual(erwartet, ZeileneditorUnitTests.Mit(typ).Zeileneditor!.AbschlussMediumVisibility);

        [TestMethod]
        public void AMediumAloneFillsTheFinishAndIsWrittenBack()
        {
            var vm = ZeileneditorUnitTests.Mit(QuestionType.Properties);
            var editor = vm.Zeileneditor!;
            editor.MediumWaehlen = zeile =>
            {
                zeile.Schritt.ResourceFileName = "loesung.png";
                zeile.Schritt.ResourceTyp = ResourceType.Image;
                return true;
            };

            editor.MediaCommand.Execute(editor.Abschluss);
            editor.SchreibZurueck(vm.Question!);

            var abschluss = vm.Question!.Steps.Single(s => s.IsFinish);
            Assert.AreEqual("loesung.png", abschluss.ResourceFileName);

            editor.RemoveMediaCommand.Execute(editor.Abschluss);
            editor.SchreibZurueck(vm.Question);

            Assert.IsFalse(vm.Question.Steps.Any(s => s.IsFinish), "Ein geleerter Abschluss bleibt stehen.");
        }
    }
}
