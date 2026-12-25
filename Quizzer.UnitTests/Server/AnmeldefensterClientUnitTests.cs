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

namespace Quizzer.UnitTests.Server
{
    /// <summary>
    /// Das Anmeldefenster lädt mehrfach - beim Öffnen, nach dem Schließen der Einstellungen, beim
    /// Serverwechsel - und <see cref="ServerSession.CreateApi"/> entsorgt dabei den vorigen Client (M59).
    /// Gehalten wird: kein Client wird entsorgt, solange eine Anmeldung oder die Sitzung ihn benutzt.
    /// </summary>
    [TestClass]
    public class AnmeldefensterClientUnitTests
    {
        private const string Version = "/api/v1/version";
        private const string Refresh = "/api/v1/auth/refresh";
        private const string Login = "/api/v1/auth/login";

        private readonly List<(QuizzerApiClient Api, GatedServer Server)> gebaut = new();

        private string ordner = string.Empty;

        private QuizzerApiClient? abgeschlossen;

        /// <summary>Der Pfad, an dem der zuerst gebaute Server wartet, bis der Test ihn freigibt.</summary>
        private string? ersterHaeltAn;

        [TestInitialize]
        public void SetUp()
        {
            ordner = Path.Combine(Path.GetTempPath(), "quizzer-anmeldefenster-" + Guid.NewGuid().ToString("N"));
            UserSettings.UseFolderForTests(ordner);
            UserSettings.SaveServer(true, "https://quizzer.example.org", null, "anna");
            UserPrompt.Current = new ThrowingUserPrompt();

            ServerSession.ApiFactoryForTests = url =>
            {
                var server = new GatedServer(gebaut.Count == 0 ? ersterHaeltAn : null);
                var ablage = new MemoryTokenStore();
                ablage.Save("erneuern-alt");
                var api = new QuizzerApiClient(url, ablage, handler: server);
                gebaut.Add((api, server));
                return api;
            };
        }

        [TestCleanup]
        public void TearDown()
        {
            ServerSession.ApiFactoryForTests = null;
            ServerSession.UseApiForTests(null);
            foreach (var (api, _) in gebaut)
                api.Dispose();

            UserPrompt.Reset();
            UserSettings.UseFolderForTests(null);
            if (Directory.Exists(ordner))
                Directory.Delete(ordner, recursive: true);
        }

        /// <summary>Ein Fenster, dessen Abschluss nur festhält, mit welchem Client angemeldet wurde.</summary>
        private ServerLoginViewModel Fenster()
        {
            var vm = new ServerLoginViewModel();
            vm.CompleteForTests = api =>
            {
                abgeschlossen = api;
                vm.SignedIn = true;
                return Task.CompletedTask;
            };
            return vm;
        }

        [TestMethod]
        public async Task AReloadAfterSignInLeavesTheClientOfTheSessionAlone()
        {
            UserSettings.SaveRememberSignIn(true);
            var vm = Fenster();

            await vm.LoadForTestAsync();
            var sitzung = ServerSession.Api;
            Assert.AreSame(sitzung, abgeschlossen, "Vorbedingung: die gemerkte Anmeldung ist durch.");

            // Wie nach dem Schließen der Einstellungen im Anmeldefenster.
            await vm.LoadForTestAsync();

            Assert.AreSame(sitzung, ServerSession.Api, "Nach der Anmeldung gehört der Client dem Abgleich.");
            Assert.AreEqual(1, gebaut.Count);
            await sitzung!.GetVersionAsync();
        }

        [TestMethod]
        public async Task AReloadWaitsForARunningSignIn()
        {
            UserSettings.SaveRememberSignIn(true);
            ersterHaeltAn = Refresh;
            var vm = Fenster();

            var erster = vm.LoadForTestAsync();
            await gebaut[0].Server.ReachedAsync();
            var zweiter = vm.LoadForTestAsync();
            gebaut[0].Server.Release();
            await Task.WhenAll(erster, zweiter);

            Assert.AreEqual(1, gebaut.Count, "Der zweite Lauf darf den Client der laufenden Anmeldung nicht ersetzen.");
            Assert.AreSame(gebaut[0].Api, abgeschlossen);
            await gebaut[0].Api.GetVersionAsync();
        }

        [TestMethod]
        public async Task ANewerRequestDuringTheProbeStopsTheOlderSignIn()
        {
            UserSettings.SaveRememberSignIn(true);
            ersterHaeltAn = Version;
            var vm = Fenster();

            var erster = vm.LoadForTestAsync();
            await gebaut[0].Server.ReachedAsync();
            // Wie ein Serverwechsel, während die Probe am ersten Server noch läuft.
            var zweiter = vm.LoadForTestAsync();
            gebaut[0].Server.Release();
            await Task.WhenAll(erster, zweiter);

            Assert.IsFalse(gebaut[0].Server.Cancelled, "Der Client der laufenden Probe darf nicht entsorgt werden.");
            Assert.AreEqual(string.Empty, vm.Error);
            Assert.AreEqual(2, gebaut.Count);
            Assert.AreEqual(0, gebaut[0].Server.Count(Refresh), "Der überholte Lauf meldet nicht mehr an.");
            Assert.AreSame(gebaut[1].Api, abgeschlossen);
            Assert.AreSame(gebaut[1].Api, ServerSession.Api);
        }

        [TestMethod]
        public async Task ASignInWaitsForAPendingReloadAndUsesItsClient()
        {
            UserSettings.SaveRememberSignIn(false);
            ersterHaeltAn = Version;
            var vm = Fenster();

            var erster = vm.LoadForTestAsync();
            await gebaut[0].Server.ReachedAsync();
            var zweiter = vm.LoadForTestAsync();
            vm.Password = "Kennwort-123456";
            var anmelden = ((AsyncRelayCommand)vm.SignInCommand).ExecuteAsync(null);
            gebaut[0].Server.Release();
            await Task.WhenAll(erster, zweiter, anmelden);

            Assert.IsFalse(gebaut[0].Server.Cancelled, "Der Client der laufenden Probe darf nicht entsorgt werden.");
            Assert.AreEqual(string.Empty, vm.Error);
            Assert.AreEqual(0, gebaut[0].Server.Count(Login), "Über den ersetzten Client geht keine Anmeldung mehr.");
            Assert.AreEqual(1, gebaut[1].Server.Count(Login));
            Assert.AreSame(gebaut[1].Api, abgeschlossen);
        }

        /// <summary>Beantwortet Version, Erneuern und Anmelden - und hält an einem Pfad an, bis der Test freigibt.</summary>
        private sealed class GatedServer(string? haeltAn) : HttpMessageHandler
        {
            private readonly TaskCompletionSource reached = new(TaskCreationOptions.RunContinuationsAsynchronously);
            private readonly TaskCompletionSource released = new(TaskCreationOptions.RunContinuationsAsynchronously);
            private readonly List<string> paths = new();

            public Task ReachedAsync() => reached.Task.WaitAsync(TimeSpan.FromSeconds(10));

            public void Release() => released.TrySetResult();

            /// <summary>Ob der gehaltene Abruf abgebrochen wurde - das geschieht, wenn sein Client entsorgt wird.</summary>
            public bool Cancelled { get; private set; }

            public int Count(string path)
            {
                lock (paths)
                    return paths.Count(p => p == path);
            }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                var path = request.RequestUri!.AbsolutePath;
                lock (paths)
                    paths.Add(path);

                if (path == haeltAn)
                {
                    reached.TrySetResult();
                    try
                    {
                        await released.Task.WaitAsync(cancellationToken);
                    }
                    catch (OperationCanceledException)
                    {
                        Cancelled = true;
                        throw;
                    }
                }

                return path switch
                {
                    Version => ErsatzServer.Json(HttpStatusCode.OK, new VersionResponse(1, 2, "test")),
                    Refresh or Login => ErsatzServer.Json(HttpStatusCode.OK, new TokenResponse(
                        "zugang", DateTimeOffset.UtcNow.AddMinutes(15), "erneuern-neu", DateTimeOffset.UtcNow.AddDays(14),
                        new AccountInfo(Guid.NewGuid(), "anna", AccountRole.Member, Guid.NewGuid(), "Anna", false))),
                    _ => ErsatzServer.Json(HttpStatusCode.NotFound, new ApiError("Nicht gefunden.")),
                };
            }
        }
    }
}
