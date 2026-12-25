using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Helpers;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Schrittbau;
using Quizzer.DataModels.Questions.Sonderregeln;

namespace Quizzer.LogicUnitTests.DataModels.NeueTypen
{
    /// <summary>Was die vier Typen aus M54 verlangen und welche Regeln für sie gelten.</summary>
    [TestClass]
    public class NeueTypenRegelnUnitTests
    {
        private static T Frage<T>(Action<T>? mehr = null) where T : QuestionBase, new()
        {
            var frage = new T { Id = Guid.NewGuid(), Designation = "Frage", DesignationShort = "F", CategoryId = Guid.NewGuid(), QuestionText = "?" };
            mehr?.Invoke(frage);
            return frage;
        }

        private static string[] Befunde(QuestionBase frage) => QuestionValidator.Validate(frage).Select(i => i.Code).ToArray();

        private static SongQuestion Lied(int start, params int[] laengen) => Frage<SongQuestion>(f =>
        {
            f.Steps.AddRange(new Liedstufen("lied.mp3", start, laengen).WendeAn([]));

            for (var i = 0; i < f.Steps.Count; i++)
                f.Steps[i].SequenceNumber = (i + 1) * 10;

            f.Steps.Add(new QuestionStepResource { SequenceNumber = 900, IsFinish = true, StepText = "Titel" });
        });

        [TestMethod]
        public void ACompleteQuestionHasNoIssues()
        {
            QuestionBase[] fragen =
            [
                Frage<LocationQuestion>(f => { f.ImageFileName = "karte.png"; f.Ziel = new Bildpunkt(0.2, 0.3); }),
                Lied(0, 1000, 3000),
                Frage<TopListQuestion>(f => f.Entries = "a\nb\nc"),
                Frage<FreeTextQuestion>(f => f.AcceptedAnswers = "Wien"),
            ];

            foreach (var frage in fragen)
                Assert.AreEqual(0, Befunde(frage).Length, $"{frage.Typ}: {string.Join(", ", Befunde(frage))}");
        }

        [TestMethod]
        public void WhatIsMissingIsNamed()
        {
            CollectionAssert.IsSubsetOf(new[] { NeueTypenChecks.LocationImageMissing, NeueTypenChecks.LocationTargetMissing }, Befunde(Frage<LocationQuestion>()));
            CollectionAssert.Contains(Befunde(Frage<SongQuestion>()), NeueTypenChecks.SongFileMissing);
            CollectionAssert.Contains(Befunde(Frage<TopListQuestion>(f => f.Entries = "a\nb")), NeueTypenChecks.TopListTooShort);
            CollectionAssert.Contains(Befunde(Frage<TopListQuestion>(f => f.Entries = "Rom\nBern\nrom")), NeueTypenChecks.TopListAmbiguous);
            CollectionAssert.Contains(Befunde(Frage<FreeTextQuestion>()), NeueTypenChecks.AcceptedAnswerMissing);
        }

        [TestMethod]
        public void ATargetOutsideTheImageCountsAsMissing()
            => CollectionAssert.Contains(Befunde(Frage<LocationQuestion>(f => { f.TargetX = 5; f.TargetY = 0.5; })), NeueTypenChecks.LocationTargetMissing);

        [TestMethod]
        [DataRow("1/3/10", "1000,3000,10000")]
        [DataRow("10 / 3 / 0,5", "500,3000,10000")]
        [DataRow("2; 2; 4", "2000,4000")]
        [DataRow("", null)]
        [DataRow("1 / x", null)]
        [DataRow("0 / 3", null)]
        [DataRow("1/2/3/4/5/6/7/8/9", null)]
        public void TheStageLengthsAreReadInOrder(string text, string? erwartet)
            => Assert.AreEqual(erwartet, Liedstufen.LiesLaengen(text) is { } l ? string.Join(",", l) : null);

        [TestMethod]
        public void EveryStageStartsAtTheSamePlaceAndPlaysLonger()
        {
            var lied = Lied(30000, 1000, 3000, 10000);
            var gelesen = Liedstufen.Lies(lied);

            Assert.AreEqual("lied.mp3", gelesen.Datei);
            Assert.AreEqual(30000, gelesen.StartMs);
            Assert.AreEqual("1 / 3 / 10", gelesen.LaengenText);
            CollectionAssert.AreEqual(new[] { 31000, 33000, 40000 }, lied.Steps.Where(s => !s.IsFinish).Select(s => s.MediaEndMs).ToArray());
        }

        /// <summary>Fehlte die Id, löschte das Speichern den Schritt und legte ihn neu an.</summary>
        [TestMethod]
        public void ReopeningASongKeepsItsSteps()
        {
            var lied = Lied(0, 1000, 3000);
            var vorher = lied.Steps.Select(s => s.Id).ToArray();
            var composer = StepComposers.For(QuestionType.Song);

            composer.Schreib(lied, composer.Lies(lied));

            CollectionAssert.AreEqual(vorher, lied.Steps.Select(s => s.Id).ToArray());
        }

        [TestMethod]
        public void OnlyTheTopListPlaysWithoutSpecialRulesAndAnswerTime()
        {
            var zelle = new GameGridCoordinate { SpecialRule = CellSpecialRule.Stake };
            var spiel = new Game { AnswerSeconds = 30 };

            foreach (var typ in new[] { QuestionType.Location, QuestionType.Song, QuestionType.TopList, QuestionType.FreeText })
            {
                var frage = Factory.CreateNewQuestion(typ);
                var erwartet = typ != QuestionType.TopList;

                Assert.AreEqual(erwartet, SpecialRuleProfiles.Applies(zelle, frage, false), $"{typ}: Sonderregel");
                Assert.AreEqual(erwartet ? 30 : 0, Antwortzeit.Fuer(spiel, frage), $"{typ}: Antwortzeit");
            }
        }

        [TestMethod]
        public void RulesThatNeedWordsSkipThePlaceQuestion()
        {
            foreach (var regel in SpecialRuleProfiles.All.Where(r => r.NeedsWords))
            {
                Assert.IsFalse(regel.PasstZuFrage(new LocationQuestion()), regel.DisplayName);
                Assert.IsTrue(regel.PasstZuFrage(new FreeTextQuestion()), regel.DisplayName);
                Assert.AreNotEqual(string.Empty, regel.QuestionTypeHint);
            }
        }
    }
}
