using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Client;
using Quizzer.DataModels;
using Quizzer.DataModels.Transfer.Server;
using Quizzer.Server;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;

namespace Quizzer.UnitTests.Server
{
    /// <summary>
    /// Cloudflare Access vor dem Server (M56): Das Paket bringt den Zugangsschlüssel mit, das Programm schickt
    /// ihn mit jeder Anfrage - aber nur an den Server, für den er gedacht ist. Fängt Access die Anfrage ab, sagt
    /// die Meldung das, statt an einer Anmeldeseite zu scheitern.
    /// </summary>
    [TestClass]
    public class AccessServiceTokenUnitTests
    {
        private const string Tunnel = "https://quizzer.example.org";

        private const string Id = "0123456789abcdef.access";

        private const string Geheimnis = "fedcba9876543210fedcba9876543210";

        private string basis = string.Empty;

        private string ordnerVorher = string.Empty;

        [TestInitialize]
        public void SetUp()
        {
            basis = Path.Combine(Path.GetTempPath(), "quizzer-access-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(basis, "programm"));
            ordnerVorher = ServerPreset.Folder;
            ServerPreset.Folder = Path.Combine(basis, "programm");
            UserSettings.UseFolderForTests(Path.Combine(basis, "einstellungen"));
        }

        [TestCleanup]
        public void TearDown()
        {
            ServerSession.Api?.Dispose();
            ServerSession.UseApiForTests(null);
            ServerPreset.Folder = ordnerVorher;
            UserSettings.UseFolderForTests(null);
            if (Directory.Exists(basis))
                Directory.Delete(basis, recursive: true);
        }

        private void Vorgabe(string inhalt)
            => File.WriteAllText(Path.Combine(basis, "programm", ServerPreset.FileName), inhalt);

        private void VorgabeMitSchluessel(string url = Tunnel)
            => Vorgabe($$"""{ "ServerUrl": "{{url}}", "AccessClientId": "{{Id}}", "AccessClientSecret": "{{Geheimnis}}" }""");

        [TestMethod]
        public async Task TheKeyTravelsWithEveryRequest()
        {
            var server = new Mitschnitt(_ => Json(HttpStatusCode.OK, new VersionResponse(ApiInfo.ApiVersion, 1, "test")));
            using var api = new QuizzerApiClient(ServerSession.NormalizeUrl(Tunnel), new MemoryTokenStore(), handler: server)
            {
                ServiceToken = AccessServiceToken.From(Id, Geheimnis),
            };

            await api.GetVersionAsync();
            await api.GetVersionAsync();

            Assert.AreEqual(2, server.Anfragen.Count);
            foreach (var anfrage in server.Anfragen)
            {
                Assert.AreEqual(Id, anfrage.GetValueOrDefault(AccessServiceToken.ClientIdHeader));
                Assert.AreEqual(Geheimnis, anfrage.GetValueOrDefault(AccessServiceToken.ClientSecretHeader));
            }
        }

        [TestMethod]
        public async Task WithoutAKeyNoAccessHeaderIsSent()
        {
            var server = new Mitschnitt(_ => Json(HttpStatusCode.OK, new VersionResponse(ApiInfo.ApiVersion, 1, "test")));
            using var api = new QuizzerApiClient(ServerSession.NormalizeUrl(Tunnel), new MemoryTokenStore(), handler: server);

            await api.GetVersionAsync();

            Assert.IsFalse(server.Anfragen.Single().Keys.Any(k => k.StartsWith("CF-Access", StringComparison.OrdinalIgnoreCase)));
        }

        /// <summary>Beide Stellen, an denen das Programm einen Client baut: die Anmeldung und die Probe in den Einstellungen.</summary>
        [TestMethod]
        public void TheKeyFromThePackageReachesLoginAndSettingsProbe()
        {
            VorgabeMitSchluessel();
            UserSettings.SaveServer(true, Tunnel, null, null);

            var anmeldung = ServerSession.CreateApi();
            using var probe = ServerSession.CreateProbe(ServerSession.NormalizeUrl(Tunnel), null);

            Assert.AreEqual(AccessServiceToken.From(Id, Geheimnis), anmeldung.ServiceToken);
            Assert.AreEqual(AccessServiceToken.From(Id, Geheimnis), probe.ServiceToken);
        }

        /// <summary>Ein zweiter Server, die lokale Tür, Tailscale: sie bekommen das Geheimnis des Tunnels nicht.</summary>
        [TestMethod]
        [DataRow("https://127.0.0.1:8543")]
        [DataRow("https://quizzer.example.org:8443")]
        [DataRow("https://anderer.example.org")]
        public void AnotherServerDoesNotGetTheKey(string andererServer)
        {
            VorgabeMitSchluessel();

            Assert.IsNotNull(ServerPreset.ServiceTokenFor(ServerSession.NormalizeUrl("https://QUIZZER.example.org/")), "derselbe Server, anders geschrieben");
            Assert.IsNull(ServerPreset.ServiceTokenFor(ServerSession.NormalizeUrl(andererServer)));
        }

        [TestMethod]
        [DataRow("""{ "ServerUrl": "https://quizzer.example.org" }""")]
        [DataRow("""{ "ServerUrl": "https://quizzer.example.org", "AccessClientId": "0123456789abcdef.access" }""")]
        [DataRow("""{ "ServerUrl": "https://quizzer.example.org", "AccessClientSecret": "fedcba9876543210" }""")]
        [DataRow("""{ "ServerUrl": "https://quizzer.example.org", "AccessClientId": " ", "AccessClientSecret": "fedcba9876543210" }""")]
        [DataRow("""{ "ServerUrl": "https://quizzer.example.org", "AccessClientId": "0123.access", "AccessClientSecret": "zwei\nzeilen" }""")]
        [DataRow("""{ "AccessClientId": "0123456789abcdef.access", "AccessClientSecret": "fedcba9876543210" }""")]
        [DataRow("kein json")]
        public void HalfAKeyIsNoKeyAndDoesNotThrow(string inhalt)
        {
            Vorgabe(inhalt);

            Assert.IsNull(ServerPreset.ServiceTokenFor(ServerSession.NormalizeUrl(Tunnel)));
        }

        [TestMethod]
        public void TheAddressFromThePackageStillAppliesWithAKey()
        {
            VorgabeMitSchluessel();

            Assert.IsTrue(ServerPreset.ApplyIfUnset());

            Assert.AreEqual(Tunnel, UserSettings.Load().ServerUrl);
            Assert.IsFalse(File.ReadAllText(UserSettings.FilePath).Contains(Geheimnis),
                "Das Geheimnis bleibt im Programmordner - in den Einstellungen hat es nichts verloren.");
        }

        [TestMethod]
        public void TheSecretStaysOutOfMessagesAndLogs()
        {
            var schluessel = AccessServiceToken.From(Id, Geheimnis)!;

            Assert.IsFalse(schluessel.ToString().Contains(Geheimnis), schluessel.ToString());
            Assert.IsFalse($"{schluessel}".Contains(Geheimnis));
        }

        /// <summary>
        /// Ohne gültigen Schlüssel leitet Access zur Anmeldeseite um (gemessen 2026-12-25: 302 auf
        /// &lt;team&gt;.cloudflareaccess.com) oder sagt mit einer HTML-Seite ab.
        /// </summary>
        [TestMethod]
        public async Task TheLoginPageOfAccessIsNotMistakenForTheServer()
        {
            var umleitung = new HttpResponseMessage(HttpStatusCode.Found);
            umleitung.Headers.Location = new Uri("https://team.cloudflareaccess.com/cdn-cgi/access/login/quizzer.example.org?kid=abc");
            StringAssert.Contains((await AbgefangenAsync(umleitung)).Message, "Cloudflare Access");

            var absage = new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("<html>Forbidden</html>", null, "text/html") };
            Assert.AreEqual(QuizzerApiClient.AccessBlocked, (await AbgefangenAsync(absage)).Message);
        }

        /// <summary>Die Gegenrichtung: Was der Server selbst ablehnt, bleibt seine Meldung - sonst hieße jedes fehlende Recht „Access".</summary>
        [TestMethod]
        public async Task ARefusalOfTheServerItselfStaysHis()
        {
            var eigene = new Mitschnitt(_ => Json(HttpStatusCode.Forbidden, new ApiError("Dafür fehlt die Berechtigung.")));
            using var api = new QuizzerApiClient(ServerSession.NormalizeUrl(Tunnel), new MemoryTokenStore(), handler: eigene);
            Assert.AreEqual("Dafür fehlt die Berechtigung.", (await Assert.ThrowsExactlyAsync<ApiException>(() => api.GetVersionAsync())).Message);

            var leer = new Mitschnitt(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));
            using var ohneRumpf = new QuizzerApiClient(ServerSession.NormalizeUrl(Tunnel), new MemoryTokenStore(), handler: leer);
            await Assert.ThrowsExactlyAsync<ApiException>(() => ohneRumpf.GetVersionAsync());

            var woanders = new HttpResponseMessage(HttpStatusCode.Found);
            woanders.Headers.Location = new Uri("https://cloudflareaccess.com.example.net/login");
            using var fremd = new QuizzerApiClient(ServerSession.NormalizeUrl(Tunnel), new MemoryTokenStore(), handler: new Mitschnitt(_ => woanders));
            Assert.AreEqual(HttpStatusCode.Found, (await Assert.ThrowsExactlyAsync<ApiException>(() => fremd.GetVersionAsync())).StatusCode);
        }

        /// <summary>Folgte das Programm einer Umleitung, gingen die Kopfzeilen des Schlüssels an die neue Adresse mit.</summary>
        [TestMethod]
        public void TheProgramFollowsNoRedirect()
        {
            using var handler = QuizzerApiClient.CreateHandler(null);

            Assert.IsFalse(handler.AllowAutoRedirect);
        }

        private static async Task<ServerUnreachableException> AbgefangenAsync(HttpResponseMessage antwort)
        {
            using var api = new QuizzerApiClient(ServerSession.NormalizeUrl(Tunnel), new MemoryTokenStore(), handler: new Mitschnitt(_ => antwort))
            {
                ServiceToken = AccessServiceToken.From(Id, Geheimnis),
            };
            return await Assert.ThrowsExactlyAsync<ServerUnreachableException>(() => api.GetVersionAsync());
        }

        private static HttpResponseMessage Json(HttpStatusCode status, object body)
            => new(status) { Content = JsonContent.Create(body, body.GetType(), options: QuizzerApiClient.Json) };

        private sealed class Mitschnitt(Func<HttpRequestMessage, HttpResponseMessage> antwort) : HttpMessageHandler
        {
            public List<Dictionary<string, string>> Anfragen { get; } = new();

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Anfragen.Add(request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase));
                return Task.FromResult(antwort(request));
            }
        }
    }
}
