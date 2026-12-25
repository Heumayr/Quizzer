using LocalBuzzer.Service.Base;
using LocalBuzzer.Service.Base.States;
using LocalBuzzer.Service.Hubs.Accessors;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Buzzer;
using static LocalBuzzer.Service.Base.States.BuzzerKeySelector;

namespace Quizzer.LogicUnitTests.LocalBuzzer.Base.States
{
    /// <summary>Die Antworten kommen mit dem Beamer (M62): was verdeckt ist, geht an kein Telefon und lässt sich nicht wählen.</summary>
    [TestClass]
    public class AntwortaufdeckungUnitTests
    {
        private static readonly Guid Frage = Guid.NewGuid();

        private readonly LayoutStateManager states = new(new GameAccessor());

        private BuzzerKeySelector Tasten => states.BuzzerKeySelector;

        private BuzzerKeySelectorInfo Telefon => (BuzzerKeySelectorInfo)Tasten.BuzzerStateInfo;

        private void LegeAus(IEnumerable<string>? aufgedeckt, Action<BuzzerKeySelectorInfo>? anders = null)
        {
            var info = new BuzzerKeySelectorInfo
            {
                QuestionId = Frage,
                KeysAndDesignations = new() { ["A"] = "Rom", ["B"] = "Paris", ["C"] = "Wien" },
                MaxAllowedSelections = 3,
                Prompts = ["Italien", "Frankreich", "Österreich"],
            };
            anders?.Invoke(info);
            Tasten.SetKeys(info, aufgedeckt);
            states.ResetLayouts(1, BuzzerControlsLayout.KeySelect);
        }

        private static string Namen(BuzzerKeySelectorInfo info) => string.Concat(info.KeysAndDesignations.Keys.Order());

        [TestMethod]
        public void ThePhoneLearnsAnAnswerOnlyOnceItIsRevealed()
        {
            LegeAus([]);
            Assert.AreEqual("", Namen(Telefon));
            Assert.AreEqual(3, Telefon.Pending);
            Assert.AreEqual(0, Telefon.Prompts.Count, "Die Begriffe der Zuordnung stehen vor dem Beamer am Telefon.");

            Assert.IsTrue(Tasten.Reveal(Frage, ["A"]));
            Assert.AreEqual("A", Namen(Telefon));
            Assert.AreEqual(2, Telefon.Pending);
            Assert.AreEqual(3, Telefon.Prompts.Count);

            Assert.IsFalse(Tasten.Reveal(Frage, ["A"]), "Nichts Neues, trotzdem ginge ein Stand hinaus.");
            Assert.IsFalse(Tasten.Reveal(Guid.NewGuid(), ["B"]), "Eine andere Frage deckt hier auf.");

            states.ResetLayouts(1, BuzzerControlsLayout.KeySelect);
            Assert.AreEqual("A", Namen(Telefon), "Runde zurücksetzen verändert, was aufgedeckt ist.");
        }

        [TestMethod]
        public void WithoutStepwiseRevealAllAnswersAreThereAtOnce()
        {
            LegeAus(null);

            Assert.AreEqual("ABC", Namen(Telefon));
            Assert.AreEqual(0, Telefon.Pending);
            Assert.IsTrue(Tasten.IsCompleteOrder(["C"]));
        }

        [TestMethod]
        public void MultipleChoiceIsAnsweredFromTheFirstAnswerOnButNeverWithAHiddenOne()
        {
            LegeAus([]);
            Assert.IsFalse(Tasten.IsCompleteOrder([]), "Vor der ersten Antwort zählt eine leere Abgabe.");

            Tasten.Reveal(Frage, ["A"]);
            Assert.IsTrue(Tasten.IsCompleteOrder(["A"]));
            Assert.IsFalse(Tasten.IsCompleteOrder(["B"]), "Eine verdeckte Antwort lässt sich wählen.");
        }

        [TestMethod]
        public void OrderAndTrueFalseWaitForTheLastAnswer()
        {
            LegeAus(["A", "B"], i => i.TrueFalse = true);
            Assert.IsFalse(Tasten.IsCompleteOrder(["A"]), "Wahr oder falsch zählt, bevor alle Aussagen stehen.");
            Tasten.Reveal(Frage, ["C"]);
            Assert.IsTrue(Tasten.IsCompleteOrder(["A"]));

            LegeAus(["A", "B"], i => { i.Ordered = true; i.MaxAllowedSelections = 2; });
            Assert.IsFalse(Tasten.IsCompleteOrder(["A", "B"]));
        }

        [TestMethod]
        public void SpectatorsSeeAndVoteOnlyWhatIsRevealed()
        {
            var publikum = states.Audience;
            var zuschauer = new global::LocalBuzzer.Service.Base.Publikum.Spectator(Guid.NewGuid(), "10.0.0.1");
            bool Stimme(string key) => publikum.TryVote(zuschauer, new AudienceBallot { Key = key, ResetCount = states.ResetCount });

            publikum.Open(Frage);
            LegeAus([]);
            Assert.AreEqual(0, publikum.StateFor(zuschauer.Id).Options.Count);

            Tasten.Reveal(Frage, ["A"]);
            CollectionAssert.AreEqual(new[] { "A" }, publikum.StateFor(zuschauer.Id).Options.Keys.ToArray());
            Assert.IsFalse(Stimme("B"), "Eine Stimme für eine verdeckte Antwort zählt.");
            Assert.IsTrue(Stimme("A"));
        }
    }
}
