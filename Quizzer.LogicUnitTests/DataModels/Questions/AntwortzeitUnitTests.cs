using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Transfer;

namespace Quizzer.LogicUnitTests.DataModels.Questions
{
    /// <summary>Welche Antwortzeit gilt (M52): die der Frage vor der des Spiels, 0 heißt ohne.</summary>
    [TestClass]
    public class AntwortzeitUnitTests
    {
        [TestMethod]
        [DataRow(30, null, 30, DisplayName = "leer: wie im Spiel")]
        [DataRow(30, 60, 60, DisplayName = "eigene Zeit")]
        [DataRow(30, 0, 0, DisplayName = "0 schaltet ab")]
        [DataRow(0, 20, 20, DisplayName = "nur diese Frage")]
        [DataRow(0, null, 0, DisplayName = "keine")]
        public void TheQuestionGoesBeforeTheGame(int spiel, int? frage, int erwartet)
            => Assert.AreEqual(erwartet, Antwortzeit.Fuer(new Game { AnswerSeconds = spiel }, new DefaultQuestion { AnswerSeconds = frage }));

        [TestMethod]
        public void AMinigameHasItsOwnClock()
            => Assert.AreEqual(0, Antwortzeit.Fuer(new Game { AnswerSeconds = 30 }, new MinigameQuestion { AnswerSeconds = 30 }));

        /// <summary>Ein Bündel mit unmöglichen Zeiten wird abgewiesen, die Grenzen selbst gehen durch.</summary>
        [TestMethod]
        public void ABundleWithImpossibleTimesIsRefused()
        {
            static GameExportDocument Dokument(int spiel, int? frage, int? start, int? ende)
            {
                var dokument = new GameExportDocument { Spiel = new() { AnswerSeconds = spiel } };
                dokument.Kategorien.Add(new() { Designation = "K" });
                dokument.Fragen.Add(new() { AnswerSeconds = frage, Schritte = [new() { MediaStartMs = start, MediaEndMs = ende }] });
                return dokument;
            }

            GameExportSerializer.Pruefe(Dokument(0, null, null, null));
            GameExportSerializer.Pruefe(Dokument(600, 600, 0, Medienausschnitt.MaxMs));

            foreach (var falsch in new[] { Dokument(-1, null, null, null), Dokument(601, null, null, null), Dokument(0, 601, null, null),
                         Dokument(0, null, -1, null), Dokument(0, null, null, Medienausschnitt.MaxMs + 1) })
                Assert.ThrowsExactly<InvalidDataException>(() => GameExportSerializer.Pruefe(falsch));
        }
    }
}
