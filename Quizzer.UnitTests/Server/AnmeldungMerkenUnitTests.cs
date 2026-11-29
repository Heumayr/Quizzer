using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.Client;
using Quizzer.DataModels;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Transfer.Server;
using Quizzer.Server;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Windows;

namespace Quizzer.UnitTests.Server
{
    /// <summary>
    /// „Anmeldung merken" (M39) gegen einen Ersatzserver: mit Haken meldet der gemerkte Schlüssel beim
    /// Start selbst an, ohne Haken bleibt es bei M28 „immer fragen". Je Riegel ein Fall, in dem es
    /// trotz Haken beim Formular bleibt.
    /// </summary>
    [TestClass]
    public class AnmeldungMerkenUnitTests
    {
        private string ordner = string.Empty;

        private string? versionVorher;

        private QuizzerApiClient? abgeschlossen;

        [TestInitialize]
        public void SetUp()
        {
            ordner = Path.Combine(Path.GetTempPath(), "quizzer-merken-" + Guid.NewGuid().ToString("N"));
            UserSettings.UseFolderForTests(ordner);
            versionVorher = ClientUpdate.RunningVersion;
            UserPrompt.Current = new ThrowingUserPrompt();
            abgeschlossen = null;
        }

        [TestCleanup]
        public void TearDown()
        {
            ClientUpdate.RunningVersion = versionVorher;
            ServerSession.UseApiForTests(null);
            UserPrompt.Reset();
            UserSettings.UseFolderForTests(null);
            if (Directory.Exists(ordner))
                Directory.Delete(ordner, recursive: true);
        }

        private static TokenResponse Tokens(AccountRole role = AccountRole.Member, bool totp = false) => new(
            "zugang", DateTimeOffset.UtcNow.AddMinutes(15), "erneuern-neu", DateTimeOffset.UtcNow.AddDays(14),
            new AccountInfo(Guid.NewGuid(), "anna", role, Guid.NewGuid(), "Anna", totp));

        /// <summary>Ein Server, der Version, Erneuern und Anmelden beantwortet - und auf Wunsch ein neueres Paket nennt.</summary>
        private static ErsatzServer Server(HttpResponseMessage? erneuern = null, ClientPackageInfo? paket = null)
            => new((pfad, _) => pfad switch
            {
                "/api/v1/version" => ErsatzServer.Json(HttpStatusCode.OK, new VersionResponse(1, 2, "test")),
                "/api/v1/auth/refresh" => erneuern ?? ErsatzServer.Json(HttpStatusCode.OK, Tokens()),
                "/api/v1/auth/login" => ErsatzServer.Json(HttpStatusCode.OK, Tokens()),
                "/api/v1/client/latest" when paket != null => ErsatzServer.Json(HttpStatusCode.OK, paket),
                _ => ErsatzServer.Json(HttpStatusCode.NotFound, new ApiError("Nicht gefunden.")),
            });

        /// <summary>Ein Client mit gemerktem Erneuerungsschlüssel - wie nach einer früheren Anmeldung.</summary>
        private static QuizzerApiClient Api(ErsatzServer server, bool gemerkt = true)
        {
            var ablage = new MemoryTokenStore();
            if (gemerkt)
                ablage.Save("erneuern-alt");

            var api = new QuizzerApiClient(new Uri("https://quizzer.example.org/api/v1/"), ablage, handler: server);
            ServerSession.UseApiForTests(api);
            return api;
        }

        private ServerLoginViewModel Fenster(bool merken) => new()
        {
            RememberSignIn = merken,
            CompleteForTests = api => { abgeschlossen = api; return Task.CompletedTask; },
        };

        private static bool Erneuert(ErsatzServer server) => server.Anfragen.Any(a => a.Pfad == "/api/v1/auth/refresh");

        [TestMethod]
        public async Task WithTheBoxTickedTheRememberedKeySignsInWithoutAPassword()
        {
            var server = Server();
            var api = Api(server);
            var vm = Fenster(merken: true);

            await vm.ProbeAsync(api);
            Assert.IsTrue(await vm.TryAutoSignInAsync(api));

            Assert.AreSame(api, abgeschlossen);
            Assert.IsTrue(Erneuert(server));
            Assert.IsFalse(server.Anfragen.Any(a => a.Pfad == "/api/v1/auth/login"), "Ein Kennwort darf dabei nie hinausgehen.");
        }

        [TestMethod]
        public async Task WithoutTheBoxItStaysAtAlwaysAsk()
        {
            var server = Server();
            var api = Api(server);
            var vm = Fenster(merken: false);

            await vm.ProbeAsync(api);
            Assert.IsFalse(await vm.TryAutoSignInAsync(api));

            Assert.IsNull(abgeschlossen);
            Assert.IsFalse(Erneuert(server), "M28: ohne Haken wird der gemerkte Schlüssel beim Start nicht benutzt.");
        }

        [TestMethod]
        public async Task AnExpiredKeyLeavesTheFormWithAHint()
        {
            var server = Server(erneuern: ErsatzServer.Json(HttpStatusCode.Unauthorized, new ApiError("Abgelaufen.")));
            var api = Api(server);
            var vm = Fenster(merken: true);

            await vm.ProbeAsync(api);
            Assert.IsFalse(await vm.TryAutoSignInAsync(api));

            Assert.IsNull(abgeschlossen);
            Assert.AreEqual(ServerLoginViewModel.RememberedSignInExpired, vm.Error);
            Assert.AreEqual(Visibility.Visible, vm.FormVisibility);
        }

        [TestMethod]
        public async Task AnAdminWithoutTwoFactorHasToGoThroughTheForm()
        {
            var server = Server(erneuern: ErsatzServer.Json(HttpStatusCode.OK, Tokens(AccountRole.Admin, totp: false)));
            var api = Api(server);
            var vm = Fenster(merken: true);

            await vm.ProbeAsync(api);
            Assert.IsFalse(await vm.TryAutoSignInAsync(api));

            Assert.IsNull(abgeschlossen);
            Assert.AreEqual(ServerLoginViewModel.AdminNeedsTwoFactor, vm.Error);
        }

        [TestMethod]
        public async Task AnOfferedNewVersionIsShownInsteadOfSigningIn()
        {
            ClientUpdate.RunningVersion = ClientUpdateUnitTests.Older;
            var bytes = ClientUpdateUnitTests.Zip(ClientUpdate.ExeName, "Quizzer.dll");
            var server = Server(paket: ClientUpdateUnitTests.InfoFor(ClientUpdateUnitTests.Newer, bytes));
            var api = Api(server);
            var vm = Fenster(merken: true);

            await vm.ProbeAsync(api);
            Assert.IsFalse(await vm.TryAutoSignInAsync(api));

            Assert.AreEqual(Visibility.Visible, vm.UpdateVisibility);
            Assert.IsNull(abgeschlossen);
            Assert.IsFalse(Erneuert(server));
        }

        [TestMethod]
        public async Task AnUnreachableServerOffersOfflineInsteadOfSigningIn()
        {
            var server = new ErsatzServer((_, _) => throw new HttpRequestException("Verbindung abgelehnt."));
            var api = Api(server);
            var vm = Fenster(merken: true);

            await vm.ProbeAsync(api);
            Assert.IsFalse(await vm.TryAutoSignInAsync(api));

            Assert.IsNull(abgeschlossen);
            CollectionAssert.AreEqual(new[] { "/api/v1/version" }, server.Anfragen.Select(a => a.Pfad).ToArray(),
                "Ist der Server nicht da, kein zweiter vergeblicher Versuch - der Offline-Knopf soll gleich dastehen.");
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task ASignInWithPasswordStoresTheChoice(bool merken)
        {
            UserSettings.SaveRememberSignIn(!merken);
            Api(Server(), gemerkt: false);
            var vm = Fenster(merken);
            vm.UserName = "anna";
            vm.Password = "Kennwort-123456";

            await ((AsyncRelayCommand)vm.SignInCommand).ExecuteAsync(null);

            Assert.IsNotNull(abgeschlossen, vm.Error);
            Assert.AreEqual(merken, UserSettings.Load().RememberSignIn);
        }

        [TestMethod]
        public async Task SigningOutForgetsTheChoice()
        {
            UserSettings.SaveRememberSignIn(true);

            await ServerSession.SignOutAsync();

            Assert.IsFalse(UserSettings.Load().RememberSignIn, "Nach „Abmelden“ fragt der nächste Start wieder.");
        }
    }
}
