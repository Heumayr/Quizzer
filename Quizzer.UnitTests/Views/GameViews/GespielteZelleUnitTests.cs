using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.ViewModels;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>Was in einer gespielten Zelle steht (M82): beim Minispiel, wer Punkte bekommen hat, auch wenn niemand „richtig“ lag.</summary>
    [TestClass]
    public class GespielteZelleUnitTests
    {
        private static GameGridCoordinateViewModel Zelle(QuestionBase frage, params QuestionResult[] ergebnisse)
        {
            var zelle = new GameGridCoordinate { Id = Guid.NewGuid(), QuestionBase = frage, IsDone = true };

            foreach (var ergebnis in ergebnisse)
                zelle.QuestionResults.Add(ergebnis);

            return new GameGridCoordinateViewModel(zelle);
        }

        private static QuestionResult Ergebnis(string name, bool richtig = false, int punkte = 0, int minus = 0) => new()
        {
            Player = new Player { Id = Guid.NewGuid(), Designation = name, DisplayName = name },
            CorrectAnswered = richtig,
            Score = punkte,
            MinusScore = minus,
        };

        [TestMethod]
        public void AMinigameShowsWhoGotPoints()
        {
            var zelle = Zelle(new MinigameQuestion(), Ergebnis("Anna", punkte: 150), Ergebnis("Bert", minus: 150), Ergebnis("Clara"));

            Assert.IsTrue(zelle.ShowWinners);
            Assert.AreEqual("Anna", zelle.WinnerEntries.Single().DisplayName);
        }

        [TestMethod]
        public void AMinigameWithoutPointsWasPlayedNotFailed()
        {
            var zelle = Zelle(new MinigameQuestion(), Ergebnis("Anna"));

            Assert.IsTrue(zelle.ShowFailed);
            Assert.AreEqual("Gespielt", zelle.OhneGewinnerText);
        }

        /// <summary>Gegenrichtung: Trostpunkte machen aus einer falschen Antwort keine gelöste Frage.</summary>
        [TestMethod]
        public void AQuestionStillNeedsTheRightAnswer()
        {
            var zelle = Zelle(new DefaultQuestion(), Ergebnis("Anna", punkte: 50));

            Assert.IsFalse(zelle.HasWinners);
            Assert.AreEqual("Nicht gelöst", zelle.OhneGewinnerText);
        }
    }
}
