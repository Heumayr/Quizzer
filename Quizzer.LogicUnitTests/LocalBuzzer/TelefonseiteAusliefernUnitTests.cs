using LocalBuzzer.Service;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Net;

namespace Quizzer.LogicUnitTests.LocalBuzzer
{
    /// <summary>
    /// AP16: die Telefone fragen bei jeder Datei nach, statt nach einer Aktualisierung alte Skripte zu benutzen. Ohne
    /// <c>Cache-Control</c> schätzt der Browser selbst, wie lange er eine Datei ohne Rückfrage wiederverwendet.
    /// </summary>
    [TestClass]
    public sealed class TelefonseiteAusliefernUnitTests
    {
        private BuzzerServer server = null!;
        private HttpClient http = null!;

        [TestInitialize]
        public async Task StartServer()
        {
            server = new BuzzerServer();
            await HubTest.StartAsync(server, 0);
            http = new HttpClient { BaseAddress = new Uri($"http://{server.GetListeningIpPorts().Single()}") };
        }

        [TestCleanup]
        public async Task StopServer()
        {
            http?.Dispose();
            if (server != null)
                await server.DisposeAsync();
        }

        [TestMethod]
        [DataRow("/")]
        [DataRow("/JS/index.js")]
        [DataRow("/styles/mainstyles.css")]
        public async Task EveryFileIsRevalidatedBeforeUse(string pfad)
        {
            using var erste = await http.GetAsync(pfad);

            Assert.AreEqual(HttpStatusCode.OK, erste.StatusCode);
            Assert.AreEqual("no-cache", erste.Headers.CacheControl?.ToString(), $"{pfad} darf ohne Rückfrage wiederverwendet werden.");
            Assert.IsNotNull(erste.Headers.ETag, $"{pfad} trägt kein ETag - dann käme bei jeder Rückfrage die ganze Datei.");

            using var frage = new HttpRequestMessage(HttpMethod.Get, pfad);
            frage.Headers.IfNoneMatch.Add(erste.Headers.ETag);
            using var zweite = await http.SendAsync(frage);

            Assert.AreEqual(HttpStatusCode.NotModified, zweite.StatusCode, $"{pfad} ist unverändert und kommt trotzdem noch einmal.");
            Assert.AreEqual("no-cache", zweite.Headers.CacheControl?.ToString(), $"{pfad}: auch die 304 muss die Angabe tragen.");
        }
    }
}
