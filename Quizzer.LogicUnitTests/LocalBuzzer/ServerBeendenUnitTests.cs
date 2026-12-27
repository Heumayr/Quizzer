using LocalBuzzer.Service;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.TestShared;
using System.Diagnostics;
using System.Net.WebSockets;

namespace Quizzer.LogicUnitTests.LocalBuzzer
{
    /// <summary>
    /// „Server beenden" mit verbundenen Telefonen (M82): sie verbinden sich sofort neu und landeten im Server, der gerade
    /// zumachte. Er wartete dann bis zu 30 Sekunden auf sie, und so lange stand auf den Telefonen „verbunden".
    /// <para>
    /// Offen steht die Tuer, solange noch ein Telefon nicht geantwortet hat - deshalb ist hier eines dabei, das schlaeft.
    /// </para>
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class ServerBeendenUnitTests
    {
        private const int TestPort = TestPorts.ServerBeenden;

        private readonly List<HubConnection> telefone = new();
        private readonly List<HubConnection> abschied = new();
        private ClientWebSocket? schlafend;
        private Game game = null!;
        private BuzzerServer server = null!;

        [TestInitialize]
        public async Task StartServer()
        {
            game = new Game { Id = Guid.NewGuid(), Designation = "Testspiel" };
            foreach (var name in new[] { "Anna", "Bert", "Clara", "Dennis" })
            {
                var p = new Player { Id = Guid.NewGuid(), Designation = name, DisplayName = name };
                game.PlayerXGames.Add(new PlayerXGame { Id = Guid.NewGuid(), GameId = game.Id, PlayerId = p.Id, Player = p });
            }

            server = new BuzzerServer { GetGame = () => game };
            await HubTest.StartAsync(server, TestPort);
        }

        [TestCleanup]
        public async Task StopServer()
        {
            schlafend?.Dispose();
            foreach (var t in telefone)
                await t.DisposeAsync();
            await server.DisposeAsync();
        }

        [TestMethod]
        public async Task StoppingDoesNotWaitForPhonesThatComeStraightBack()
        {
            await VerbindeAlleAsync();
            await VerbindeSchlafendesTelefonAsync();

            var uhr = Stopwatch.StartNew();
            await server.StopAsync();

            Assert.IsTrue(uhr.Elapsed < TimeSpan.FromSeconds(5), $"Das Beenden dauerte {uhr.Elapsed.TotalSeconds:0.0} s.");
            Assert.IsTrue(await TestNetwork.WarteAsync(() => telefone.All(t => t.State != HubConnectionState.Connected), 3000),
                "Ein Telefon hält sich noch für verbunden.");
        }

        /// <summary>Mehrmals, weil es beim ersten Beenden nach dem Programmstart auch ohne Wartezeit gut ging - erst danach nicht mehr.</summary>
        [TestMethod]
        public async Task EveryPhoneHearsThatItIsOver()
        {
            await VerbindeAlleAsync();

            for (var runde = 1; runde <= 6; runde++)
            {
                await server.StopAsync();

                Assert.IsTrue(await TestNetwork.WarteAsync(() => AnzahlAbschiede() == 4 * runde, 1000),
                    $"Beim {runde}. Beenden: {AnzahlAbschiede() - 4 * (runde - 1)} von 4 Telefonen haben erfahren, dass Schluss ist.");

                await HubTest.StartAsync(server, TestPort);
                Assert.IsTrue(await TestNetwork.WarteAsync(() => telefone.All(t => t.State == HubConnectionState.Connected), 8000));
            }
        }

        /// <summary>Nach dem naechsten Start sind alle von selbst wieder da - ohne neuen QR-Code.</summary>
        [TestMethod]
        public async Task AfterTheNextStartThePhonesComeBackByThemselves()
        {
            await VerbindeAlleAsync();

            await server.StopAsync();
            await HubTest.StartAsync(server, TestPort);

            Assert.IsTrue(await TestNetwork.WarteAsync(() => telefone.All(t => t.State == HubConnectionState.Connected), 8000),
                "Nicht alle Telefone sind wieder da: " + string.Join(", ", telefone.Select(t => t.State)));
        }

        private int AnzahlAbschiede()
        {
            lock (abschied) return abschied.Count;
        }

        /// <summary>Ein Telefon mit gesperrtem Bildschirm: verbunden, antwortet aber auf nichts mehr.</summary>
        private async Task VerbindeSchlafendesTelefonAsync()
        {
            schlafend = new ClientWebSocket();
            await schlafend.ConnectAsync(new Uri($"ws://127.0.0.1:{TestPort}/zuschauer?kennung={Guid.NewGuid():N}"), CancellationToken.None);
            await schlafend.SendAsync("{\"protocol\":\"json\",\"version\":1}\u001e"u8.ToArray(), WebSocketMessageType.Text, true, CancellationToken.None);
            await Task.Delay(200);
        }

        private async Task VerbindeAlleAsync()
        {
            foreach (var spieler in game.Players!)
            {
                var telefon = new HubConnectionBuilder()
                    .WithUrl($"http://127.0.0.1:{TestPort}/hub?key={server.AccessKeys.SchluesselFuer(spieler.Id)}")
                    .WithAutomaticReconnect(Enumerable.Range(0, 20).Select(i => TimeSpan.FromMilliseconds(i == 0 ? 0 : 500)).ToArray())
                    .Build();
                telefon.On(BuzzerServer.ServerEnds, () => { lock (abschied) abschied.Add(telefon); });
                telefone.Add(telefon);
                await telefon.StartAsync();
            }

            Assert.IsTrue(await TestNetwork.WarteAsync(() => game.Players!.All(p => p.ConnectionState == PlayerConnection.Connected)));
        }
    }
}
