using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Schrittbau;

namespace Quizzer.LogicUnitTests.DataModels.Questions
{
    /// <summary>Anfang und Ende von Ton und Video (M52): was man eintippt, was dabei herauskommt, was die Prüfung sagt.</summary>
    [TestClass]
    public class MedienausschnittUnitTests
    {
        [TestMethod]
        [DataRow("", 0)]
        [DataRow("83", 83_000)]
        [DataRow("1:23", 83_000)]
        [DataRow("1:23,5", 83_500)]
        [DataRow("0:07.25", 7_250)]
        [DataRow(" 1:02:03 ", 3_723_000)]
        public void ATimeIsReadAsTyped(string text, int erwartet)
        {
            Assert.IsTrue(Medienausschnitt.TryLies(text, out var ms));
            Assert.AreEqual(erwartet, ms);
        }

        [TestMethod]
        [DataRow("abc")]
        [DataRow("-5")]
        [DataRow("1:75")]
        [DataRow("1:")]
        [DataRow("1,5:10")]
        [DataRow("1:2:3:4")]
        [DataRow("25:00:00")]
        [DataRow("1e9")]
        public void WhatIsNoTimeIsRefused(string text) => Assert.IsFalse(Medienausschnitt.TryLies(text, out _));

        [TestMethod]
        [DataRow(0, "")]
        [DataRow(7_250, "0:07,25")]
        [DataRow(83_000, "1:23")]
        [DataRow(3_723_050, "1:02:03,05")]
        public void TheShownTimeReadsBackTheSame(int ms, string erwartet)
        {
            Assert.AreEqual(erwartet, Medienausschnitt.Text(ms));
            Assert.IsTrue(Medienausschnitt.TryLies(erwartet, out var zurueck));
            Assert.AreEqual(ms, zurueck);
        }

        [TestMethod]
        public void AnEndThatIsNotBehindTheStartPlaysToTheEndAndIsReported()
        {
            Assert.IsNull(new Medienausschnitt(5_000, 5_000).Ende);
            Assert.AreEqual(TimeSpan.FromSeconds(6), new Medienausschnitt(5_000, 6_000).Ende);

            var frage = new DefaultQuestion();
            frage.Steps.Add(new QuestionStepResource { ResourceTyp = ResourceType.Audio, ResourceFileName = "a.mp3", MediaStartMs = 5_000, MediaEndMs = 4_000 });
            Assert.IsTrue(QuestionValidator.Validate(frage).Any(i => i.Code == QuestionValidator.MediaEndBeforeStart), "Ende vor Anfang wird nicht gemeldet.");

            frage.Steps[0].MediaEndMs = 0;
            Assert.IsFalse(QuestionValidator.Validate(frage).Any(i => i.Code == QuestionValidator.MediaEndBeforeStart), "Ein leeres Ende gilt als Fehler.");
        }

        [TestMethod]
        public void TheMaskWritesIntoTheStepAndKeepsTheOldValueOnNonsense()
        {
            var schritt = new QuestionStepResource { ResourceTyp = ResourceType.Audio, ResourceFileName = "a.mp3" };
            var zeile = new StepZeile(schritt);
            var gemeldet = 0;
            zeile.PropertyChanged += (_, e) => gemeldet += e.PropertyName == nameof(StepZeile.Ausschnitt) ? 1 : 0;

            zeile.Ausschnitt.Von = "0:30";
            zeile.Ausschnitt.Bis = "0:45,5";
            zeile.Ausschnitt.Bis = "quatsch";

            Assert.AreEqual((30_000, 45_500), (schritt.MediaStartMs, schritt.MediaEndMs));
            Assert.AreEqual("0:45,5", zeile.Ausschnitt.Bis);
            Assert.AreEqual(3, gemeldet, "Die Maske erfährt nichts von der Eingabe und prüft nicht neu.");
            Assert.IsTrue(zeile.Ausschnitt.IstMoeglich);

            schritt.ResourceTyp = ResourceType.Image;
            Assert.IsFalse(zeile.Ausschnitt.IstMoeglich, "Ein Bild hat keinen Anfang.");
        }
    }
}
