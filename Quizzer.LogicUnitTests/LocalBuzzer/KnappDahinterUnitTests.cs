using LocalBuzzer.Service;
using LocalBuzzer.Service.Base;
using LocalBuzzer.Service.Base.States;
using LocalBuzzer.Service.Hubs.Accessors;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.TestShared;

namespace Quizzer.LogicUnitTests.LocalBuzzer
{
    /// <summary>M82: wer nach dem Gewinner gedrückt hat, und wie viel später.</summary>
    [TestClass]
    public class KnappDahinterUnitTests
    {
        private readonly Player anna = new() { Id = Guid.NewGuid(), Designation = "Anna" };
        private readonly Player bert = new() { Id = Guid.NewGuid(), Designation = "Bert" };
        private readonly Player clara = new() { Id = Guid.NewGuid(), Designation = "Clara" };
        private readonly StellbareUhr uhr = new();
        private readonly AnswerLock antwortsperre = new();
        private readonly TeamBuzzLock teamsperre = new();
        private TeamRoster teams = TeamRoster.Empty;

        private BuzzerState Buzzer()
        {
            var buzzer = new BuzzerState(new GameAccessor(), antwortsperre, teamsperre, () => teams, uhr);
            buzzer.Reset();
            return buzzer;
        }

        private static TeamRosterEntry Team(Guid id) => new(id, "Team", 0, string.Empty);

        [TestMethod]
        public void EveryoneIsMeasuredAgainstTheWinner()
        {
            var buzzer = Buzzer();
            Assert.IsTrue(buzzer.TryBuzz(anna));

            uhr.Vor(TimeSpan.FromMilliseconds(80));
            Assert.AreEqual(80, buzzer.TakeLate(bert)?.TotalMilliseconds);
            uhr.Vor(TimeSpan.FromMilliseconds(40));

            Assert.AreEqual(120, buzzer.TakeLate(clara)?.TotalMilliseconds);
            Assert.IsNull(buzzer.TakeLate(bert), "Wer weiterdrückt, wird nicht später.");
            Assert.IsNull(buzzer.TakeLate(anna), "Der Gewinner war nicht hinter sich selbst.");
        }

        [TestMethod]
        public void WithoutAWinnerNobodyIsLate()
        {
            var buzzer = Buzzer();
            Assert.IsNull(buzzer.TakeLate(bert));

            buzzer.TryBuzz(anna);
            Assert.IsNotNull(buzzer.TakeLate(bert));

            buzzer.Reset();
            Assert.IsNull(buzzer.TakeLate(clara), "Die neue Runde hat noch keinen Gewinner.");
            buzzer.TryBuzz(clara);
            Assert.IsNotNull(buzzer.TakeLate(bert), "In der neuen Runde zählt er wieder.");
        }

        /// <summary>Im Sperrmodus sperrt der Buzzer das Team nicht - der eigene Mitspieler käme trotzdem nicht als Nächster dran.</summary>
        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void TeammatesOfTheWinnerDoNotCount(bool buzzerSperrtTeam)
        {
            var rot = Guid.NewGuid();
            teams = new TeamRoster(true, new Dictionary<Guid, TeamRosterEntry>
            {
                [anna.Id] = Team(rot), [bert.Id] = Team(rot), [clara.Id] = Team(Guid.NewGuid()),
            });
            teamsperre.Enabled = buzzerSperrtTeam;
            var buzzer = Buzzer();
            buzzer.TryBuzz(anna);

            Assert.IsNull(buzzer.TakeLate(bert));
            Assert.IsNotNull(buzzer.TakeLate(clara));

            // Rot hat falsch geantwortet, jetzt ist Clara dran: Bert ist nur draußen, solange sein Team gesperrt ist.
            buzzer.Reset();
            Assert.IsTrue(buzzer.TryBuzz(clara));
            Assert.AreEqual(buzzerSperrtTeam, buzzer.TakeLate(bert) == null);
        }

        [TestMethod]
        public void WhoMayNotAnswerIsNotLateEither()
        {
            antwortsperre.Restrict([anna.Id, clara.Id]);
            var buzzer = Buzzer();
            buzzer.TryBuzz(anna);

            Assert.IsNull(buzzer.TakeLate(bert));
            Assert.IsNotNull(buzzer.TakeLate(clara));
        }

        /// <summary>Mit echten Verbindungen: der zweite Druck kommt beim Spielleiter an, mit der Marke der laufenden Runde.</summary>
        [TestMethod]
        public async Task TheGameMasterHearsOfTheSecondBuzz()
        {
            var game = new Game { Id = Guid.NewGuid(), Designation = "Testspiel" };
            foreach (var p in new[] { anna, bert })
                game.PlayerXGames.Add(new PlayerXGame { Id = Guid.NewGuid(), GameId = game.Id, PlayerId = p.Id, Player = p });

            await using var server = new BuzzerServer { GetGame = () => game };
            await HubTest.StartAsync(server, TestPorts.KnappDahinter);
            await using var annasTelefon = await VerbindeAsync(server, anna);
            await using var bertsTelefon = await VerbindeAsync(server, bert);

            var gemeldet = new List<(Player Wer, TimeSpan Abstand, int Marke)>();
            server.BuzzerController!.EventBus.BuzzedLate += (wer, abstand, marke) => gemeldet.Add((wer, abstand, marke));
            await server.BuzzerController.ResetRoundAsync(1, BuzzerControlsLayout.Buzzer);

            await annasTelefon.InvokeAsync("Buzz");
            Assert.AreEqual(0, gemeldet.Count, "Der Gewinner wurde als Nachzügler gemeldet.");
            await bertsTelefon.InvokeAsync("Buzz");

            var (wer, abstand, marke) = gemeldet.Single();
            Assert.AreEqual((bert.Id, server.BuzzerController.StateManager.ResetCount), (wer.Id, marke));
            Assert.IsTrue(abstand > TimeSpan.Zero && abstand < TimeSpan.FromSeconds(30), abstand.ToString());
            Assert.AreEqual(anna.Id, server.BuzzerController.StateManager.BuzzerState.Winner!.Id);
        }

        private static async Task<HubConnection> VerbindeAsync(BuzzerServer server, Player player)
        {
            var verbindung = new HubConnectionBuilder()
                .WithUrl($"http://127.0.0.1:{TestPorts.KnappDahinter}/hub?key={server.AccessKeys.SchluesselFuer(player.Id)}").Build();
            var zugeordnet = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            verbindung.On<object>("Assigned", _ => zugeordnet.TrySetResult());
            await verbindung.StartAsync();
            await zugeordnet.Task.WaitAsync(TimeSpan.FromSeconds(10));
            return verbindung;
        }
    }
}
