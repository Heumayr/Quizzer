using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions.Spielaufbau;

namespace Quizzer.LogicUnitTests.DataModels.Spielaufbau
{
    /// <summary>Der Stand des Abends als Text für die KI (M81).</summary>
    [TestClass]
    public class KiModerationsstandUnitTests
    {
        private readonly Game spiel = new() { Id = Guid.NewGuid(), Designation = "Quizabend", Width = 1, Height = 3 };

        [TestInitialize]
        public void SetUp()
        {
            spiel.Headers.Add(new Header { Index = 1, HeaderType = HeaderType.Column, Designation = "Berge" });

            foreach (var name in new[] { "Anna", "Bernd", "Clara" })
            {
                var spieler = new Player { Id = Guid.NewGuid(), Designation = $"{name} Nachname", DisplayName = name };
                spiel.PlayerXGames.Add(new PlayerXGame { Player = spieler, PlayerId = spieler.Id, GameId = spiel.Id });
            }

            for (var y = 0; y < 3; y++)
            {
                var frage = new DefaultQuestion { Id = Guid.NewGuid(), Designation = $"Berg {y + 1}" };
                spiel.GameGridCoordinates.Add(new GameGridCoordinate { Id = Guid.NewGuid(), Y = y, QuestionBase = frage, QuestionBaseId = frage.Id });
            }
        }

        private void Punkte(int zeile, string name, int punkte)
        {
            var zelle = spiel.GameGridCoordinates.Single(z => z.Y == zeile);
            zelle.SetDone(true, DateTimeOffset.UnixEpoch.AddMinutes(10 - zeile));
            zelle.QuestionResults.Add(new QuestionResult { PlayerId = spiel.Players.Single(p => p.DisplayName == name).Id, Score = punkte, RightCount = 1 });
        }

        [TestMethod]
        public void EqualPointsShareAPlace()
        {
            Punkte(0, "Bernd", 300);
            Punkte(1, "Clara", 300);

            var text = KiModerationsstand.Beschreibe(spiel);

            StringAssert.Contains(text, "2 von 3 Fragen gespielt");
            StringAssert.Contains(text, "1. Bernd: 300 Punkte, 1 richtig");
            StringAssert.Contains(text, "1. Clara: 300 Punkte");
            StringAssert.Contains(text, "3. Anna: 0 Punkte");
            Assert.IsFalse(text.Contains("Nachname"), "Vorgelesen und verschickt wird nur der angezeigte Name.");
        }

        [TestMethod]
        public void TheLastQuestionPlayedStandsLast()
        {
            Punkte(0, "Bernd", 300);
            Punkte(1, "Clara", -100);

            var text = KiModerationsstand.Beschreibe(spiel);

            Assert.IsTrue(text.IndexOf("„Berg 2“", StringComparison.Ordinal) < text.IndexOf("„Berg 1“", StringComparison.Ordinal), "Es zählt, wann gespielt wurde, nicht die Zeile.");
            StringAssert.Contains(text, "„Berg 1“: Punkte für Bernd");
            StringAssert.Contains(text, "„Berg 2“: niemand hat Punkte geholt");
        }

        [TestMethod]
        public void ATieCountsOnlyAtTheTop()
        {
            Punkte(0, "Bernd", 300);
            Assert.IsFalse(KiModerationsstand.Gleichstand(spiel), "Anna und Clara liegen gleichauf, aber hinten.");

            Punkte(1, "Clara", 300);
            Assert.IsTrue(KiModerationsstand.Gleichstand(spiel));
        }

        [TestMethod]
        public void TeamsStandAboveTheirPlayers()
        {
            spiel.IsTeamGame = true;
            var rot = new GameTeam { Id = Guid.NewGuid(), Name = "Team Rot" };
            var blau = new GameTeam { Id = Guid.NewGuid(), Name = "Team Blau" };
            spiel.GameTeams.AddRange([rot, blau]);
            Punkte(0, "Bernd", 300);
            spiel.QuestionResults.Single().GameTeamId = blau.Id;

            var text = KiModerationsstand.Beschreibe(spiel);

            StringAssert.Contains(text, "1. Team Blau: 300 Punkte");
            StringAssert.Contains(text, "2. Team Rot: 0 Punkte");
            Assert.IsFalse(KiModerationsstand.Gleichstand(spiel), "Im Teamspiel entscheiden die Teams.");
        }
    }
}
