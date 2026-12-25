using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Transfer.Server;
using System.Net;
using System.Net.Http.Json;

namespace Quizzer.Server.Tests
{
    /// <summary>
    /// Mehrere Anmeldungen desselben Kontos zugleich, etwa PC und Laptop. Jede schreibt in dieselbe Kontozeile - die
    /// Zeilenversion ließ bis 2026-12-25 nur eine durch, die übrigen endeten mit 500, und ihr Fehlversuch zählte nicht.
    /// </summary>
    [TestClass]
    public class GleichzeitigeAnmeldungTests
    {
        private const string Kennwort = "Richtiges-Kennwort-1";
        private const int Zugleich = 5; // so viele Fehlversuche sperren (ServerOptions.LockoutThreshold)

        private static async Task<string> NeuesKontoAsync(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory)
        {
            var admin = ServerTestHost.Authorized(factory, await ServerTestHost.LoginAsync(factory.CreateClient(), ServerTestHost.AdminUser, ServerTestHost.AdminPassword));
            var userName = "zugleich-" + Guid.NewGuid().ToString("N")[..6];
            var angelegt = await admin.PostAsJsonAsync("/api/v1/accounts", new CreateAccountRequest(userName, Kennwort, AccountRole.Member, null, "Zugleich"));
            Assert.IsTrue(angelegt.IsSuccessStatusCode, $"Konto nicht angelegt: {angelegt.StatusCode}");
            return userName;
        }

        private static async Task<List<HttpStatusCode>> MeldeAnAsync(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory, string userName, string kennwort, int anzahl)
        {
            var antworten = await Task.WhenAll(Enumerable.Range(0, anzahl).Select(_ =>
                factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(userName, kennwort))));
            return antworten.Select(a => a.StatusCode).ToList();
        }

        [TestMethod]
        public async Task EveryRightLoginSucceedsEvenAtTheSameTime()
        {
            await using var factory = ServerTestHost.CreateFactory();
            var userName = await NeuesKontoAsync(factory);

            var stand = await MeldeAnAsync(factory, userName, Kennwort, Zugleich);

            Assert.IsTrue(stand.All(s => s == HttpStatusCode.OK), string.Join(", ", stand));
        }

        /// <summary>Sonst ließe sich die Sperre umgehen, indem man die Versuche gleichzeitig schickt.</summary>
        [TestMethod]
        public async Task EveryWrongLoginCountsEvenAtTheSameTime()
        {
            await using var factory = ServerTestHost.CreateFactory();
            var userName = await NeuesKontoAsync(factory);

            var stand = await MeldeAnAsync(factory, userName, "falsch-falsch-falsch", Zugleich);
            Assert.IsTrue(stand.All(s => s == HttpStatusCode.Unauthorized), string.Join(", ", stand));

            var richtig = await MeldeAnAsync(factory, userName, Kennwort, 1);
            Assert.AreEqual(HttpStatusCode.Unauthorized, richtig[0], "Fünf Fehlversuche zugleich haben das Konto nicht gesperrt.");
        }
    }
}
