using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;

namespace Quizzer.UnitTests.Views.QuestionTypes
{
    /// <summary>
    /// Das Abschlussfeld der Typmasken (M41): wer es ausfüllt, sieht die Meldung sofort verschwinden -
    /// vorher wurden nur die Zeilen beobachtet, und „Es fehlt die Auflösung" blieb stehen.
    /// </summary>
    [TestClass]
    public class AbschlussfeldUnitTests
    {
        [TestMethod]
        public void TypingTheFinishClearsTheMessageAtOnce()
        {
            var vm = ZeileneditorUnitTests.Mit(QuestionType.Properties, f => f.CategoryId = Guid.NewGuid());
            vm.Zeileneditor!.Zeilen[0].Text = "Hinweis 1";
            vm.Revalidate();
            Assert.IsTrue(vm.Issues.Any(i => i.Code == QuestionValidator.FinishStepMissing), "Ohne Abschluss fehlt die Meldung - dann prüft dieser Test nichts.");

            vm.Zeileneditor.Abschluss!.Text = "Die Lösung";

            Assert.IsFalse(vm.Issues.Any(i => i.Code == QuestionValidator.FinishStepMissing),
                "Die Meldung bleibt stehen, obwohl der Abschluss eingetragen ist.");
        }

        /// <summary>
        /// Die Schätzfrage schreibt bei jeder Prüfung einen Vorschlag ins Abschlussfeld. Reagierte die
        /// Beobachtung darauf, prüfte die Maske im Kreis - Stapelüberlauf, und der Testlauf bräche ab.
        /// </summary>
        [TestMethod]
        public void TheEstimateSuggestionDoesNotLoop()
        {
            var vm = ZeileneditorUnitTests.Mit(QuestionType.Appreciate, f =>
            {
                f.CategoryId = Guid.NewGuid();
                ((AppreciateQestion)f).ExpectedValue = 3798;
            });

            vm.Revalidate();

            Assert.IsFalse(string.IsNullOrWhiteSpace(vm.Zeileneditor!.Abschluss!.Text), "Der Vorschlag kam nicht an.");
            Assert.IsFalse(vm.Zeileneditor.Abschluss.Beruehrt, "Ein Vorschlag ist keine eigene Eingabe.");
        }
    }
}
