using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.Client;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Transfer.Server;
using Quizzer.Server;
using System.Net;
using System.Net.Http;

namespace Quizzer.UnitTests.Server
{
    /// <summary>„Alle Daten löschen" (M68) gegen einen Ersatzserver: nichts geht hinaus, bevor jemand Ja gesagt hat.</summary>
    [TestClass]
    public class ResetDataViewModelUnitTests
    {
        private const string Route = "/api/v1/admin/reset";

        [TestCleanup]
        public void TearDown()
        {
            ServerSession.UseApiForTests(null);
            UserPrompt.Reset();
        }

        private static async Task<ErsatzServer> ServerAsync(HttpResponseMessage reset)
        {
            var server = new ErsatzServer((path, _) => path == Route ? reset : ErsatzServer.Json(HttpStatusCode.OK, new TokenResponse(
                "zugang", DateTimeOffset.UtcNow.AddMinutes(15), "erneuern", DateTimeOffset.UtcNow.AddDays(14),
                new AccountInfo(Guid.NewGuid(), "admin", AccountRole.Admin, Guid.NewGuid(), "Admin", true))));

            var api = new QuizzerApiClient(new Uri("https://quizzer.example.org/api/v1/"), new MemoryTokenStore(), handler: server);
            await api.LoginAsync("admin", "Kennwort-123456");
            server.Anfragen.Clear();
            ServerSession.UseApiForTests(api);
            return server;
        }

        private static RecordingUserPrompt Answer(bool yes)
        {
            var prompt = new RecordingUserPrompt(yes);
            UserPrompt.Current = prompt;
            return prompt;
        }

        private static HttpResponseMessage Done() => ErsatzServer.Json(HttpStatusCode.OK, new ResetDataResponse(3, 40, 5, 0, 7));

        [TestMethod]
        public async Task WithoutPasswordAndCodeNobodyIsAskedAndNothingIsSent()
        {
            var server = await ServerAsync(Done());
            var prompt = Answer(yes: true);

            foreach (var vm in new[] { new ResetDataViewModel { Password = "geheim" }, new ResetDataViewModel { Code = "123456" } })
            {
                await vm.ResetAsync();
                Assert.AreNotEqual(string.Empty, vm.Message);
            }

            Assert.AreEqual(0, prompt.Confirms.Count);
            Assert.AreEqual(0, server.Anfragen.Count);
        }

        [TestMethod]
        public async Task ANoSendsNothing()
        {
            var server = await ServerAsync(Done());
            var prompt = Answer(yes: false);

            await new ResetDataViewModel { Password = "geheim", Code = "123456" }.ResetAsync();

            Assert.AreEqual(1, prompt.Confirms.Count);
            StringAssert.Contains(prompt.Confirms[0].Message, "nicht rückgängig");
            Assert.AreEqual(0, server.Anfragen.Count);
        }

        [TestMethod]
        public async Task AYesSendsBothFactorsAndReloadsAfterwards()
        {
            var server = await ServerAsync(Done());
            var prompt = Answer(yes: true);
            var reloads = 0;

            await new ResetDataViewModel
            {
                Password = "geheim",
                Code = " 123456 ",
                RemoveOtherAccounts = true,
                ReloadForTests = () => { reloads++; return Task.CompletedTask; },
            }.ResetAsync();

            StringAssert.Contains(prompt.Confirms.Single().Message, "alle anderen Konten");
            var sent = server.Anfragen.Single(a => a.Pfad == Route).Rumpf;
            StringAssert.Contains(sent, "\"password\":\"geheim\"");
            StringAssert.Contains(sent, "\"code\":\"123456\"");
            StringAssert.Contains(sent, "\"removeOtherAccounts\":true");
            Assert.AreEqual(1, reloads);
            StringAssert.Contains(prompt.Informations.Single(), "40 Fragen");
        }

        [TestMethod]
        public async Task ARefusalStaysInTheWindowAndReloadsNothing()
        {
            await ServerAsync(ErsatzServer.Json(HttpStatusCode.BadRequest, new ApiError("Kennwort oder Code stimmt nicht.")));
            var prompt = Answer(yes: true);
            var vm = new ResetDataViewModel { Password = "geheim", Code = "123456", ReloadForTests = () => throw new AssertFailedException("nicht abholen") };

            await vm.ResetAsync();

            Assert.AreEqual("Kennwort oder Code stimmt nicht.", vm.Message);
            Assert.AreEqual(string.Empty, vm.Code, "Ein Code gilt nur einmal.");
            Assert.AreEqual(0, prompt.Informs.Count);
        }

        [TestMethod]
        public async Task AFailedReloadStillSaysThatTheServerIsEmpty()
        {
            await ServerAsync(Done());
            var prompt = Answer(yes: true);

            await new ResetDataViewModel
            {
                Password = "geheim",
                Code = "123456",
                ReloadForTests = () => throw new ServerUnreachableException("weg", new HttpRequestException()),
            }.ResetAsync();

            StringAssert.Contains(prompt.Informations.Single(), "Der Server ist zurückgesetzt");
            StringAssert.Contains(prompt.Informations.Single(), "Vom Server neu laden");
        }
    }
}
