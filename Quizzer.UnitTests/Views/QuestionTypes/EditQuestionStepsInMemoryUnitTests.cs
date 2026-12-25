using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Helpers;
using Quizzer.DataModels.Models.Base;
using Quizzer.Views.QuestionTypes;

namespace Quizzer.UnitTests.Views.QuestionTypes
{
    /// <summary>
    /// Schritte werden im Editor gehalten und erst beim Speichern geschrieben.
    /// <para>
    /// Frueher schrieb der Schritt-Dialog jeden Schritt sofort in die Datenbank. Weil dafuer
    /// die Frage schon existieren musste, hat der Frage-Editor sie vor jedem Schritt still
    /// vorab gespeichert - eine halbfertige Frage stand danach im Bestand, auch wenn der
    /// Spielleiter abgebrochen hat.
    /// </para>
    /// </summary>
    [TestClass]
    public class EditQuestionStepsInMemoryUnitTests
    {
        private static EditQuestionViewModel EditorFor(QuestionType typ, params string[] schritte)
        {
            var question = Factory.CreateNewQuestion(typ);
            question.Designation = "Testfrage";
            question.DesignationShort = "TF";
            question.CategoryId = Guid.NewGuid();

            for (var i = 0; i < schritte.Length; i++)
                question.Steps.Add(new() { Id = Guid.NewGuid(), Designation = schritte[i], StepText = schritte[i], SequenceNumber = (i + 1) * 10, IsResult = i == 0 && typ == QuestionType.MultipleChoice });

            return new EditQuestionViewModel { Question = question };
        }

        private static void Entferne(EditQuestionViewModel vm, string text)
            => vm.Zeileneditor!.RemoveRowCommand.Execute(vm.Zeileneditor.Zeilen.Single(z => z.Text == text));

        [TestMethod]
        public void RemovingARowTakesTheStepOutOfTheQuestionInMemory()
        {
            var vm = EditorFor(QuestionType.Default, "bleibt", "faellt weg");

            Entferne(vm, "faellt weg");
            vm.UebernimmZeilen(); // das tut das Speichern, bevor es schreibt

            CollectionAssert.AreEqual(
                new[] { "bleibt" },
                vm.Question!.Steps.Where(s => !s.IsStart && !s.IsFinish).Select(s => s.StepText).ToArray());
        }

        /// <summary>
        /// Eine Multiple-Choice-Frage braucht zwei Antworten. Nimmt man eine weg, muss die
        /// Pruefung sofort anschlagen - sonst faellt es erst beim Speichern auf.
        /// </summary>
        [TestMethod]
        public void RemovingARowRevalidatesImmediately()
        {
            var vm = EditorFor(QuestionType.MultipleChoice, "Wien", "Graz");
            vm.Revalidate();
            Assert.IsTrue(vm.CanSave);

            Entferne(vm, "Graz");

            Assert.IsFalse(vm.CanSave, "Zu wenige Optionen muessen sofort auffallen.");
        }
    }
}
