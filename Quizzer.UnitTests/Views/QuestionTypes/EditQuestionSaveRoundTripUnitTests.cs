using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Helpers;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Views.QuestionTypes;

namespace Quizzer.UnitTests.Views.QuestionTypes
{
    /// <summary>
    /// Der Weg, der frueher das Vorab-Speichern gebraucht hat: eine neue Frage anlegen,
    /// Schritte hinzufuegen, speichern. Hier gegen die echte Testdatenbank, weil genau hier
    /// stille Verluste entstuenden.
    /// </summary>
    [TestClass]
    public class EditQuestionSaveRoundTripUnitTests
    {
        private Category category = null!;
        private readonly List<Guid> createdQuestions = new();

        [TestInitialize]
        public async Task CreateCategory()
        {
            using var ctrl = new CategoriesController();
            category = new Category { Id = Guid.NewGuid(), Designation = $"Kat-{Guid.NewGuid():N}" };
            await ctrl.InsertAsync(category);
            await ctrl.SaveChangesAsync();
        }

        [TestCleanup]
        public async Task Cleanup()
        {
            using (var ctrl = new QuestionBasesController())
            {
                foreach (var id in createdQuestions)
                    await ctrl.DeleteAsync(id);

                await ctrl.SaveChangesAsync();
            }

            using (var ctrl = new CategoriesController())
            {
                await ctrl.DeleteAsync(category.Id);
                await ctrl.SaveChangesAsync();
            }
        }

        private EditQuestionViewModel NewEditor()
        {
            var question = Factory.CreateNewQuestion(QuestionType.Default);
            question.Id = Guid.NewGuid();
            question.Designation = $"Frage-{Guid.NewGuid():N}";
            question.DesignationShort = "F";
            question.CategoryId = category.Id;

            createdQuestions.Add(question.Id);

            return new EditQuestionViewModel { Question = question };
        }

        private static QuestionStepResource Step(string name, int sequence)
            => new() { Id = Guid.NewGuid(), Designation = name, StepText = name, SequenceNumber = sequence };

        private static async Task<int> StepCountInDatabaseAsync(Guid questionId)
        {
            using var ctrl = new QuestionBasesController();
            var loaded = await ctrl.GetAsync(questionId);
            return loaded?.Steps.Count ?? -1;
        }

        [TestMethod]
        public async Task ANewQuestionWithStepsIsStoredCompletely()
        {
            var vm = NewEditor();
            vm.Question!.Steps.Add(Step("Hinweis 1", 10));
            vm.Question.Steps.Add(Step("Hinweis 2", 20));

            await vm.VMSaveAsync();

            Assert.AreEqual(2, await StepCountInDatabaseAsync(vm.Question.Id),
                "Genau hier gingen die Schritte frueher verloren, wenn nicht vorab gespeichert wurde.");
        }

        /// <summary>
        /// Der eigentliche Gewinn: bis zum Speichern steht nichts im Bestand.
        /// </summary>
        [TestMethod]
        public async Task NothingIsWrittenBeforeSaving()
        {
            var vm = NewEditor();
            vm.Question!.Steps.Add(Step("Hinweis 1", 10));

            using var ctrl = new QuestionBasesController();
            var loaded = await ctrl.GetAsync(vm.Question.Id);

            Assert.IsNull(loaded,
                "Vor dem Speichern darf die halbfertige Frage nicht im Bestand stehen.");
        }

        [TestMethod]
        public async Task RemovingAStepAndSavingRemovesItFromTheDatabase()
        {
            var vm = NewEditor();
            vm.Question!.Steps.Add(Step("bleibt", 10));
            vm.Question.Steps.Add(Step("faellt weg", 20));
            await vm.VMSaveAsync();
            Assert.AreEqual(2, await StepCountInDatabaseAsync(vm.Question.Id));

            // Wieder geöffnet wie aus dem Katalog - die Maske liest die Schritte beim Öffnen.
            await vm.LoadModel(vm.Question);
            var maske = vm.Zeileneditor!;
            maske.RemoveRowCommand.Execute(maske.Zeilen.Single(z => z.Text == "faellt weg"));
            await vm.VMSaveAsync();

            Assert.AreEqual(1, await StepCountInDatabaseAsync(vm.Question.Id));
        }

        [TestMethod]
        public async Task SavingTwiceDoesNotDuplicateSteps()
        {
            var vm = NewEditor();
            vm.Question!.Steps.Add(Step("Hinweis", 10));

            await vm.VMSaveAsync();
            await vm.VMSaveAsync();

            Assert.AreEqual(1, await StepCountInDatabaseAsync(vm.Question.Id));
        }

        [TestMethod]
        public async Task EditingAStepTextIsStored()
        {
            var vm = NewEditor();
            var step = Step("alter Text", 10);
            vm.Question!.Steps.Add(step);
            await vm.VMSaveAsync();

            step.StepText = "neuer Text";
            await vm.VMSaveAsync();

            using var ctrl = new QuestionBasesController();
            var loaded = await ctrl.GetAsync(vm.Question.Id);

            Assert.AreEqual("neuer Text", loaded!.Steps.Single().StepText);
        }

        /// <summary>
        /// <b>Über die Maske gefüllt, wirklich gespeichert, in der Datenbank nachgezählt</b> (M41).
        /// <para>
        /// Die Tests darüber hängen Schritte an <c>Question.Steps</c> - an der Maske vorbei. Den
        /// Abschluss, den die Maske selbst anlegt, hat keiner je gespeichert. Gemeldet 2026-11-29:
        /// „ich kann keinen abschluss schritt ersellen und dadurch nie die frage fertig erstellen".
        /// </para>
        /// </summary>
        [TestMethod]
        [DataRow(QuestionType.Properties)]
        [DataRow(QuestionType.Reveal)]
        public async Task AFinishTypedIntoTheMaskIsStoredOnce(QuestionType typ)
        {
            var frage = Factory.CreateNewQuestion(typ);
            frage.Id = Guid.NewGuid();
            frage.Designation = $"Frage-{Guid.NewGuid():N}";
            frage.DesignationShort = "F";
            frage.CategoryId = category.Id;
            if (frage is DataModels.Models.QuestionTypes.RevealQuestion aufdeck)
            {
                aufdeck.ImageFileName = "bild.png";
                aufdeck.AreasJson = "[{\"X\":0,\"Y\":0,\"W\":0.5,\"H\":1},{\"X\":0.5,\"Y\":0,\"W\":0.5,\"H\":1}]";
            }
            createdQuestions.Add(frage.Id);

            var vm = new EditQuestionViewModel { Question = frage };
            if (typ == QuestionType.Reveal)
            {
                Base.UserPrompt.Current = new RecordingUserPrompt(answer: true);
                try { vm.Aufdecken.SchritteAngleichen(2); } finally { Base.UserPrompt.Reset(); }
            }
            else
            {
                vm.Zeileneditor!.Zeilen[0].Text = "Hinweis 1";
            }

            vm.Zeileneditor!.Abschluss!.Text = "Die Lösung";

            await vm.VMSaveAsync();

            // Mit vorab vergebener Id meldet der Editor Updated statt New - es zaehlt nur: gespeichert.
            Assert.AreNotEqual(EditResultState.None, vm.ResultState,
                "Nicht gespeichert: " + string.Join("; ", vm.Issues.Select(i => i.Code)));

            using var ctrl = new QuestionBasesController();
            var geladen = await ctrl.GetAsync(frage.Id);
            var abschluesse = geladen!.Steps.Where(s => s.IsFinish).ToList();

            Assert.AreEqual(1, abschluesse.Count, "Der Abschluss steht nicht genau einmal in der Datenbank.");
            Assert.AreEqual("Die Lösung", abschluesse[0].StepText);
        }
    }
}
