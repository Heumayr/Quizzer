using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions.Minispiele;

namespace Quizzer.LogicUnitTests.DataModels.Minispiele
{
    /// <summary>
    /// Welche Bildschirme ein Minispiel der Reihe nach zeigt (M82): wo die Art ihre eigene Tafel hat, sind die Zeilen der geheime
    /// Stoff der Runde und kommen nie einzeln dran.
    /// </summary>
    [TestClass]
    public class MinispielBildschirmeUnitTests
    {
        private static readonly string[] Zeilen = ["Leuchtturm", "Eisbär", "Regenschirm"];

        private static MinigameQuestion Baue(MinigameKind art, bool mitAbschluss = false)
        {
            var frage = new MinigameQuestion { Id = Guid.NewGuid() };
            MinigameProfiles.For(art).ApplyDefaults(frage);

            for (var i = 0; i < Zeilen.Length; i++)
                frage.Steps.Add(new QuestionStepResource { Id = Guid.NewGuid(), StepText = Zeilen[i], SequenceNumber = i * 10, IsResult = i == 0 });

            if (mitAbschluss)
                frage.Steps.Add(new QuestionStepResource { Id = Guid.NewGuid(), StepText = "Gut gemacht", SequenceNumber = 900, IsFinish = true });

            frage.CalculateOrderdSteps();

            return frage;
        }

        private static IEnumerable<object[]> MitEigenerTafel()
            => Enum.GetValues<MinigameKind>().Where(a => a != MinigameKind.Majority).Select(a => new object[] { a });

        [TestMethod]
        [DynamicData(nameof(MitEigenerTafel))]
        public void AKindWithItsOwnBoardNeverShowsItsLines(MinigameKind art)
        {
            var frage = Baue(art);

            Assert.IsTrue(frage.HasOwnBoard);
            Assert.AreEqual(4, frage.OrderedSteps.Length, "Name, Regeln, Tafel, Abschluss.");
            Assert.IsTrue(frage.OrderedSteps[0].IsStart && frage.OrderedSteps[1].IsQuestionOnly && frage.OrderedSteps[3].IsFinish);
            Assert.IsFalse(frage.OrderedSteps.Any(s => Zeilen.Contains(s.StepText)), "Der Begriff stünde am Beamer.");
            Assert.IsFalse(frage.OrderedSteps[2].IsResult, "Die Tafel ist keine Lösung, vor der gewarnt werden müsste.");
        }

        /// <summary>Der Stoff bleibt, samt Reihenfolge und Taste - nur sein Bildschirm fällt weg.</summary>
        [TestMethod]
        public void TheRoundStillReadsItsLinesInOrder()
        {
            var frage = Baue(MinigameKind.Impostor);

            CollectionAssert.AreEqual(Zeilen, MinispielInhalt.Zeilen(frage).Select(z => z.Text).ToArray());
            CollectionAssert.AreEqual(new[] { "A", "B", "C" }, frage.Steps.Select(s => s.QuestionViewKey).ToArray());
            Assert.AreEqual(3, frage.Steps.Count, "Die Tafel gehört nicht in die gespeicherten Schritte.");
        }

        [TestMethod]
        public void TheStoredFinishStepStaysTheLastScreen()
        {
            var frage = Baue(MinigameKind.Bluff, mitAbschluss: true);

            Assert.AreEqual(4, frage.OrderedSteps.Length);
            Assert.AreEqual("Gut gemacht", frage.OrderedSteps[^1].StepText);
            Assert.AreSame(frage.OrderedSteps[^1], frage.GetNextStep(frage.OrderedSteps[2]));
            Assert.AreSame(frage.OrderedSteps[2], frage.GetStepBehind(frage.OrderedSteps[^1]));
        }

        /// <summary>Gegenrichtung: bei der Mehrheit sind die Zeilen die Antworten und kommen eine nach der anderen.</summary>
        [TestMethod]
        public void TheMajorityStillRevealsItsOptionsOneByOne()
        {
            var frage = Baue(MinigameKind.Majority);

            Assert.IsFalse(frage.HasOwnBoard);
            CollectionAssert.AreEqual(Zeilen, frage.OrderedSteps.Skip(2).Take(3).Select(s => s.StepText).ToArray());
        }
    }
}
