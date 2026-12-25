using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Quizzer.Client;
using Quizzer.DataModels.Transfer.Server;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Quizzer.Server.Tests
{
    /// <summary>AP17: der Snapshot geht komprimiert über die Leitung, und nur er - Antworten mit Ausweisen bleiben, wie sie sind.</summary>
    [TestClass]
    public sealed class KomprimierungTests
    {
        private const string Snapshot = "/api/v1/sync/snapshot";

        private static async Task<HttpResponseMessage> HoleAsync(HttpClient client, string? verfahren)
        {
            using var anfrage = new HttpRequestMessage(HttpMethod.Get, Snapshot);
            if (verfahren != null)
                anfrage.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue(verfahren));

            var antwort = await client.SendAsync(anfrage);
            Assert.AreEqual(HttpStatusCode.OK, antwort.StatusCode);
            return antwort;
        }

        [TestMethod]
        [DataRow("gzip")]
        [DataRow("br")]
        public async Task TheSnapshotIsCompressedOnRequest(string verfahren)
        {
            await using var factory = ServerTestHost.CreateFactory();
            var (client, _) = await ServerTestHost.NewMemberAsync(factory, "Komprimiert");

            using var komprimiert = await HoleAsync(client, verfahren);
            CollectionAssert.AreEqual(new[] { verfahren }, komprimiert.Content.Headers.ContentEncoding.ToArray());

            // Ein altes WPF bittet nicht darum und muss weiter lesbares JSON bekommen.
            using var roh = await HoleAsync(client, null);
            Assert.AreEqual(0, roh.Content.Headers.ContentEncoding.Count);
            StringAssert.StartsWith(await roh.Content.ReadAsStringAsync(), "{");
        }

        [TestMethod]
        public async Task AnAnswerWithCredentialsIsNeverCompressed()
        {
            await using var factory = ServerTestHost.CreateFactory();
            var (_, tokens) = await ServerTestHost.NewMemberAsync(factory, "Ausweis");
            var client = factory.CreateClient();
            client.DefaultRequestHeaders.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip"));

            using var antwort = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshRequest(tokens.RefreshToken));

            Assert.AreEqual(HttpStatusCode.OK, antwort.StatusCode);
            Assert.AreEqual(0, antwort.Content.Headers.ContentEncoding.Count);
        }

        /// <summary>Der ganze Weg über eine echte https-Verbindung mit dem Handler des WPF - die übrigen Tests ersetzen ihn.</summary>
        [TestMethod]
        public async Task TheClientAsksForItAndUnpacksIt()
        {
            await using var factory = ServerTestHost.CreateFactory();
            var (_, tokens) = await ServerTestHost.NewMemberAsync(factory, "Leitung");

            var mitschrift = new Mitschrift();
            await using var echt = new HttpsTestServer(s => s.AddSingleton<IStartupFilter>(mitschrift));
            using var api = new QuizzerApiClient(echt.Adresse, new MemoryTokenStore(), echt.Fingerabdruck);
            await api.LoginAsync(tokens.Account.UserName, "Mitglieds-Kennwort-123");

            var snapshot = await api.GetSnapshotAsync();

            Assert.IsTrue(snapshot.Rows.Count > 0, "Der Snapshot kam leer an.");
            Assert.AreNotEqual(string.Empty, mitschrift.Snapshot, "Das WPF hat den Snapshot unkomprimiert bekommen.");
        }

        /// <summary>Schreibt am Server mit, womit der Snapshot komprimiert hinausging - beim Client ist er schon entpackt.</summary>
        private sealed class Mitschrift : IStartupFilter
        {
            public string? Snapshot { get; private set; }

            public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
            {
                app.Use(async (http, weiter) =>
                {
                    await weiter();
                    if (http.Request.Path == KomprimierungTests.Snapshot)
                        Snapshot = http.Response.Headers.ContentEncoding.ToString();
                });
                next(app);
            };
        }
    }
}
