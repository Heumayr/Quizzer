using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Helpers;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Sperre;

namespace Quizzer.LogicUnitTests.DataModels.Sperre
{
    /// <summary>Welche Fragenart wie sperrt - jede steht hier namentlich, eine neue wird sonst rot.</summary>
    [TestClass]
    public class SperrmodusUnitTests
    {
        private static readonly Dictionary<QuestionType, Sperrdauer> Erwartet = new()
        {
            [QuestionType.Default] = Sperrdauer.NaechsterSchritt,
            [QuestionType.Properties] = Sperrdauer.NaechsterSchritt,
            [QuestionType.Reveal] = Sperrdauer.NaechsterSchritt,
            [QuestionType.Song] = Sperrdauer.NaechsterSchritt,
            [QuestionType.MultipleChoice] = Sperrdauer.NaechsteFrage,
            [QuestionType.Appreciate] = Sperrdauer.NaechsteFrage,
            [QuestionType.Ordering] = Sperrdauer.NaechsteFrage,
            [QuestionType.Matching] = Sperrdauer.NaechsteFrage,
            [QuestionType.TrueFalse] = Sperrdauer.NaechsteFrage,
            [QuestionType.Location] = Sperrdauer.NaechsteFrage,
            [QuestionType.FreeText] = Sperrdauer.NaechsteFrage,
            [QuestionType.Minigame] = Sperrdauer.Keine,
            [QuestionType.TopList] = Sperrdauer.Keine,
        };

        private static Sperrdauer DauerFuer(QuestionType typ, WrongAnswerMode modus, CellSpecialRule regel = CellSpecialRule.None)
        {
            var frage = Factory.CreateNewQuestion(typ);
            return Sperrmodus.Dauer(new Game { WrongAnswerMode = modus }, new GameGridCoordinate { SpecialRule = regel }, frage, frage.BuzzerControlsLayout);
        }

        [TestMethod]
        public void EveryQuestionTypeHasItsLock()
        {
            foreach (var typ in Enum.GetValues<QuestionType>())
            {
                Assert.IsTrue(Erwartet.TryGetValue(typ, out var dauer), $"{typ} fehlt: wie sperrt diese Fragenart?");
                Assert.AreEqual(dauer, DauerFuer(typ, WrongAnswerMode.Lockout), typ.ToString());
                Assert.AreEqual(Sperrdauer.Keine, DauerFuer(typ, WrongAnswerMode.MinusPoints), $"{typ} sperrt im Spiel mit Minuspunkten.");
                Assert.AreEqual(dauer == Sperrdauer.NaechsterSchritt ? dauer : Sperrdauer.Keine, DauerFuer(typ, WrongAnswerMode.LockoutBuzzerOnly),
                    $"{typ} bei „nur Buzzerfragen“.");
            }
        }

        /// <summary>Eine Sonderregel straft selbst (Einsatz, Gebot); eine Teamregel nicht.</summary>
        [TestMethod]
        public void ASpecialRuleKeepsItsOwnPenaltyButATeamRuleLocks()
        {
            Assert.AreEqual(Sperrdauer.Keine, DauerFuer(QuestionType.MultipleChoice, WrongAnswerMode.Lockout, CellSpecialRule.Stake));

            var teamregel = Enum.GetValues<CellSpecialRule>().First(r => Sperrmodus.IstTeamregel(new GameGridCoordinate { SpecialRule = r }));
            Assert.AreEqual(Sperrdauer.NaechsteFrage, DauerFuer(QuestionType.MultipleChoice, WrongAnswerMode.Lockout, teamregel));
        }

        [TestMethod]
        [DataRow(WrongAnswerMode.MinusPoints, 50)]
        [DataRow(WrongAnswerMode.Lockout, 0)]
        [DataRow(WrongAnswerMode.LockoutBuzzerOnly, 0)]
        public void ALockModeCostsNoMinusPoints(WrongAnswerMode modus, int minus)
        {
            var frage = Factory.CreateNewQuestion(QuestionType.Default);
            frage.Points = 100;
            frage.MinusPoints = 50;
            var zelle = new GameGridCoordinate
            {
                Game = new Game { WrongAnswerMode = modus, DifficultyMinusMultiplier = 0, DifficultyMinusAddition = 0 },
                QuestionBase = frage,
                QuestionBaseId = frage.Id,
                Phase = 1,
            };

            zelle.CalculateAndSetCurrentPoints();

            Assert.AreEqual(minus, zelle.CurrentMinusPoints);
            Assert.IsTrue(zelle.CurrentPoints > 0, "Auch die Pluspunkte sind weg.");
        }
    }
}
