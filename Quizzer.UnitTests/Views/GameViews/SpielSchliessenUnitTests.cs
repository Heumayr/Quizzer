using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using Quizzer.Views.GameViews;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>Das Spielfeld geht mitten im Abend nicht aus Versehen zu, und solange es offen ist, schläft der Rechner nicht (M82).</summary>
    [TestClass]
    public class SpielSchliessenUnitTests
    {
        [TestCleanup]
        public void TearDown() => Wachhalten.Setzer = _ => { };

        private static Game Spiel(params bool[] gespielt)
        {
            var spiel = new Game { Id = Guid.NewGuid(), Designation = "Probe" };

            for (var i = 0; i < gespielt.Length; i++)
                spiel.GameGridCoordinates.Add(new GameGridCoordinate { Id = Guid.NewGuid(), GameId = spiel.Id, X = i, QuestionBaseId = Guid.NewGuid(), IsDone = gespielt[i] });

            return spiel;
        }

        [TestMethod]
        public void ClosingAsksWhilePhonesAreConnected()
        {
            StringAssert.Contains(GameMasterViewModel.SchliessfrageFuer(Spiel(true, false), 4), "4 Handys sind verbunden");
            StringAssert.Contains(GameMasterViewModel.SchliessfrageFuer(Spiel(false), 1), "Ein Handy ist verbunden");
        }

        /// <summary>Beim Vorbereiten und nach der Siegerehrung gibt es nichts zu verlieren - eine Rückfrage wäre dort nur im Weg.</summary>
        [TestMethod]
        public void ClosingDoesNotAskWithoutPhonesOrAfterTheLastQuestion()
        {
            Assert.IsNull(GameMasterViewModel.SchliessfrageFuer(Spiel(false), 0));
            Assert.IsNull(GameMasterViewModel.SchliessfrageFuer(Spiel(true, true), 5));
            Assert.IsNull(GameMasterViewModel.SchliessfrageFuer(null, 5));
        }

        [TestMethod]
        public void TheComputerStaysAwakeWhileTheGameIsOpen()
        {
            var verlauf = new List<bool>();

            UiTestHost.Run(() =>
            {
                Wachhalten.Setzer = verlauf.Add;
                var fenster = new GameMasterView { DataContext = new GameMasterViewModel { Game = Spiel(false) } };

                fenster.Show();
                CollectionAssert.AreEqual(new[] { true }, verlauf, "Beim Öffnen wurde der Rechner nicht wach gehalten.");

                fenster.Close();
            });

            CollectionAssert.AreEqual(new[] { true, false }, verlauf, "Nach dem Schließen darf der Rechner wieder schlafen.");
        }
    }
}
