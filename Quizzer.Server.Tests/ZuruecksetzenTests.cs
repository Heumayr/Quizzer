using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Quizzer.Client;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Transfer.Server;
using Quizzer.DataModels.Transfer.Sync;
using Quizzer.Logic.Context;
using Quizzer.Logic.Sync;
using Quizzer.Logic.Vorrat;
using System.Net;
using System.Net.Http.Json;

namespace Quizzer.Server.Tests
{
    /// <summary>
    /// „Alle Daten löschen" (M70): nur der Admin, nur mit Kennwort und frischem Code - und was weg ist, kommt über den
    /// Abgleich eines anderen Rechners nicht zurück.
    /// </summary>
    [TestClass]
    public sealed class ZuruecksetzenTests
    {
        private const string Route = "/api/v1/admin/reset";
        private const string MemberPassword = "Mitglieds-Kennwort-123";

        /// <summary>Der Datenstand gilt fuer die ganze Datenbank; die anderen Tests schicken keinen mit.</summary>
        [TestCleanup]
        public async Task TearDown()
        {
            await using var context = new DataContext();
            await context.ServerDataStates.ExecuteDeleteAsync();
        }

        private static async Task<HttpClient> AdminAsync(WebApplicationFactory<Program> factory)
            => ServerTestHost.Authorized(factory, await ServerTestHost.LoginAsync(factory.CreateClient(), ServerTestHost.AdminUser, ServerTestHost.AdminPassword));

        private static ResetDataRequest Valid(bool removeOtherAccounts = false)
            => new(ServerTestHost.AdminPassword, ServerTestHost.NextAdminCode(), removeOtherAccounts);

        private static async Task<ResetDataResponse> ResetAsync(WebApplicationFactory<Program> factory, bool removeOtherAccounts = false)
        {
            var response = await (await AdminAsync(factory)).PostAsJsonAsync(Route, Valid(removeOtherAccounts));
            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync());
            return (await response.Content.ReadFromJsonAsync<ResetDataResponse>())!;
        }

        private static async Task<(ClientHarness Client, SyncTestData.GameSet Set, TokenResponse Tokens)> MemberWithGameAsync(WebApplicationFactory<Program> factory)
        {
            var (_, tokens) = await ServerTestHost.NewMemberAsync(factory, "Franz");
            var client = await ClientHarness.CreateAsync(factory, "Pc");
            await client.Api.LoginAsync(tokens.Account.UserName, MemberPassword);
            await client.Sync.PullAsync();

            var set = await AddGameAsync(client, tokens.Account.PlayerId, "Abend");
            var pushed = await client.Sync.PushAsync();
            Assert.AreEqual(0, pushed.Rejected.Count, string.Join("; ", pushed.Rejected.Select(r => r.Message)));

            return (client, set, tokens);
        }

        private static async Task<SyncTestData.GameSet> AddGameAsync(ClientHarness client, Guid me, string name)
        {
            var set = SyncTestData.NewGame(name);
            set.Game.ModeratorPlayerId = me;
            set.Question.OwnerPlayerId = me;

            await using var local = client.Local();
            local.AddRange(set.Category, set.Question, set.Game, set.Cell);
            local.Add(new PlayerXGame { Id = Guid.NewGuid(), GameId = set.Game.Id, PlayerId = me });
            local.Add(new QuestionStepResource { Id = Guid.NewGuid(), QuestionBaseId = set.Question.Id, Designation = "Schritt" });
            local.Add(new QuestionResult { Id = Guid.NewGuid(), GameId = set.Game.Id, GameGridCoordinateId = set.Cell.Id, QuestionBaseId = set.Question.Id, PlayerId = me, Score = 100 });
            await local.SaveChangesAsync();
            return set;
        }

        /// <summary>Alle Zeilentypen des Abgleichs ausser Mitspieler - liest ueber denselben Weg wie der Client.</summary>
        private static async Task<List<SyncRow>> ContentRowsAsync()
        {
            await using var store = new SyncStore();
            return (await store.ReadAllAsync(CancellationToken.None)).Where(r => r.Type != nameof(Player)).ToList();
        }

        [TestMethod]
        public async Task NothingRemainsButTheAccountsAndTheirPlayers()
        {
            await using var factory = ServerTestHost.CreateFactory();
            var (client, _, tokens) = await MemberWithGameAsync(factory);
            await using var __ = client;
            await MinispielVorrat.CreateAsync(null);
            var guest = new Player { Id = Guid.NewGuid(), Designation = "Gast", DisplayName = "Gast" };
            await using (var context = new DataContext())
            {
                context.Players.Add(guest);
                context.GameThemes.Add(new GameTheme { Id = Guid.NewGuid(), Designation = "Testdesign", FolderName = "testdesign" });
                await context.SaveChangesAsync();
            }

            Assert.IsTrue((await ContentRowsAsync()).Count > 10);
            var result = await ResetAsync(factory);

            Assert.IsTrue(result.Games >= 1 && result.Questions >= 2 && result.Players >= 1, result.ToString());
            Assert.AreEqual(0, result.Accounts);
            Assert.AreEqual(0, (await ContentRowsAsync()).Count);

            await using (var context = new DataContext())
            {
                var players = await context.Players.Select(p => p.Id).ToListAsync();
                CollectionAssert.DoesNotContain(players, guest.Id);
                CollectionAssert.Contains(players, tokens.Account.PlayerId, "Ein Konto braucht seinen Mitspieler.");
            }

            // Beide kommen weiter hinein, der Admin mit demselben Zwei-Faktor-Geheimnis.
            await ServerTestHost.LoginAsync(factory.CreateClient(), ServerTestHost.AdminUser, ServerTestHost.AdminPassword);
            await ServerTestHost.LoginAsync(factory.CreateClient(), tokens.Account.UserName, MemberPassword);
        }

        [TestMethod]
        public async Task OnRequestOnlyTheOwnAccountRemains()
        {
            await using var factory = ServerTestHost.CreateFactory();
            var (_, tokens) = await ServerTestHost.NewMemberAsync(factory, "Mia");

            var result = await ResetAsync(factory, removeOtherAccounts: true);
            Assert.IsTrue(result.Accounts >= 1);

            await using var context = new DataContext();
            Assert.AreEqual(ServerTestHost.AdminUser, (await context.Accounts.SingleAsync()).UserName);
            Assert.AreEqual(1, await context.Players.CountAsync());

            var login = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(tokens.Account.UserName, MemberPassword));
            Assert.AreEqual(HttpStatusCode.Unauthorized, login.StatusCode);
            await ServerTestHost.LoginAsync(factory.CreateClient(), ServerTestHost.AdminUser, ServerTestHost.AdminPassword);
        }

        /// <summary>Jede Haelfte allein genuegt nicht, und ein verbrauchter Code auch nicht.</summary>
        [TestMethod]
        public async Task WithoutPasswordAndFreshCodeNothingIsDeleted()
        {
            await using var factory = ServerTestHost.CreateFactory();
            var (client, set, tokens) = await MemberWithGameAsync(factory);
            await using var __ = client;
            var admin = await AdminAsync(factory);

            var used = ServerTestHost.NextAdminCode();
            var login = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(ServerTestHost.AdminUser, ServerTestHost.AdminPassword, used));
            Assert.AreEqual(HttpStatusCode.OK, login.StatusCode);

            ResetDataRequest[] wrong =
            [
                new(ServerTestHost.AdminPassword, "", false),
                new(ServerTestHost.AdminPassword, used, false),
                new("falsches-Kennwort-1", ServerTestHost.NextAdminCode(), false),
                new("", ServerTestHost.NextAdminCode(), false),
            ];

            foreach (var request in wrong)
                Assert.AreEqual(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(Route, request)).StatusCode, request.ToString());

            var member = ServerTestHost.Authorized(factory, tokens);
            Assert.AreEqual(HttpStatusCode.Forbidden, (await member.PostAsJsonAsync(Route, Valid())).StatusCode);
            Assert.AreEqual(HttpStatusCode.Unauthorized, (await factory.CreateClient().PostAsJsonAsync(Route, Valid())).StatusCode);

            await using var context = new DataContext();
            Assert.IsTrue(await context.Games.AnyAsync(g => g.Id == set.Game.Id));
            Assert.AreEqual(0, await context.ServerDataStates.CountAsync());
        }

        /// <summary>Der Rechner eines Freundes: Altes und noch nie Uebertragenes verfaellt, danach geht es normal weiter.</summary>
        [TestMethod]
        public async Task AnotherComputerDoesNotBringTheOldDataBack()
        {
            await using var factory = ServerTestHost.CreateFactory();
            var (client, set, tokens) = await MemberWithGameAsync(factory);
            await using var __ = client;

            Assert.IsFalse(client.Sync.ServerWasReset);

            // Offline entstanden: eine neue Frage in der alten Kategorie und ein ganz neues Spiel.
            await AddGameAsync(client, tokens.Account.PlayerId, "Offline");
            await ResetAsync(factory);

            await Assert.ThrowsExactlyAsync<DataResetException>(() => client.Sync.PushAsync());
            await Assert.ThrowsExactlyAsync<DataResetException>(() => client.Sync.ResendRejectedAsync());
            using (var background = new BackgroundSync(client.Sync))
            {
                await background.FlushAsync();
                Assert.AreEqual(SyncStatus.Rejected, background.Status.Status);
                StringAssert.Contains(background.Status.Message, "Vom Server neu laden");
            }

            Assert.AreEqual(0, (await ContentRowsAsync()).Count, "Ein alter Stand darf nichts zurückbringen.");

            await client.Sync.PullAsync();
            Assert.AreEqual(0, (await ContentRowsAsync()).Count, "Auch das Abholen schickt nichts Altes vorweg.");
            Assert.IsTrue(client.Sync.ServerWasReset, "Daran erkennt der nächste Start, dass er keine Demospiele anlegen darf.");
            Assert.AreEqual(client.State.Load()!.DataEpoch, FileSyncStateStore.Deserialize(FileSyncStateStore.Serialize(client.State.Load()!)).DataEpoch);
            await using (var local = client.Local())
            {
                Assert.AreEqual(0, await local.Games.CountAsync());
                Assert.AreEqual(0, await local.QuestionBases.CountAsync());
                Assert.AreEqual(0, await local.Categories.CountAsync());
            }

            // Gegenrichtung: der neue Stand ist nicht gesperrt.
            await AddGameAsync(client, tokens.Account.PlayerId, "Neu");
            var pushed = await client.Sync.PushAsync();
            Assert.AreEqual(0, pushed.Rejected.Count);
            await using var context = new DataContext();
            Assert.AreEqual("Spiel Neu", (await context.Games.SingleAsync()).Designation);
            Assert.IsFalse(await context.Games.AnyAsync(g => g.Id == set.Game.Id));
        }

        /// <summary>Ein WPF von vor M70 nennt keinen Datenstand: vor dem Zuruecksetzen wie immer, danach „bitte aktualisieren".</summary>
        [TestMethod]
        public async Task AnOlderProgramIsToldToUpdateOnlyAfterAReset()
        {
            await using var factory = ServerTestHost.CreateFactory();
            var (member, _) = await ServerTestHost.NewMemberAsync(factory, "Alt");

            Assert.AreEqual(HttpStatusCode.OK, (await PushCategoryAsync()).StatusCode);
            await ResetAsync(factory);

            var refused = await PushCategoryAsync();
            Assert.AreEqual(HttpStatusCode.UpgradeRequired, refused.StatusCode);
            StringAssert.Contains((await refused.Content.ReadFromJsonAsync<ApiError>())!.Message, "aktualisieren");
            Assert.AreEqual(0, (await ContentRowsAsync()).Count);

            Task<HttpResponseMessage> PushCategoryAsync() => member.PostAsJsonAsync("/api/v1/sync/push", new SyncPushRequest
            {
                Upserts = [SyncTestData.New(new Category { Id = Guid.NewGuid(), Designation = "Alt" })],
            }, QuizzerApiClient.Json);
        }

        [TestMethod]
        public async Task MediaAndSubmissionsGoButTextureSettingsAndPackageStay()
        {
            var root = Path.Combine(ServerTestHost.MediaRoot, "reset");
            await using var factory = ServerTestHost.CreateFactory(extra: new Dictionary<string, string?> { ["Quizzer:MediaRoot"] = root });
            var skin = DataModels.Themes.ThemeAssets.Texturen.First().Dateiname;

            string[] gone = [Path.Combine("Resources", "bild.png"), Path.Combine("Themes", "alt", skin), "spieler.png", Path.Combine(".einreichungen", "links.json")];
            string[] stay = [skin, Path.Combine(".ki", "einstellungen.json"), Path.Combine("client", "Quizzer-1.0.0.zip")];

            foreach (var file in gone.Concat(stay))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(root, file))!);
                await File.WriteAllTextAsync(Path.Combine(root, file), "x");
            }

            var result = await ResetAsync(factory);

            Assert.AreEqual(3, result.MediaFiles);
            foreach (var file in gone)
                Assert.IsFalse(File.Exists(Path.Combine(root, file)), file);
            foreach (var file in stay)
                Assert.IsTrue(File.Exists(Path.Combine(root, file)), file);
        }

        /// <summary>Pushes, die gleichzeitig laufen: danach steht nichts vom alten Datenstand in der Datenbank.</summary>
        [TestMethod]
        public async Task APushRunningDuringTheResetLeavesNothingBehind()
        {
            await using var factory = ServerTestHost.CreateFactory();
            var (member, _) = await ServerTestHost.NewMemberAsync(factory, "Eilig");
            var admin = await AdminAsync(factory);
            var request = Valid();
            using var stop = new CancellationTokenSource();
            var accepted = 0;

            var pushes = Enumerable.Range(0, 6).Select(_ => Task.Run(async () =>
            {
                while (!stop.IsCancellationRequested)
                {
                    var response = await member.PostAsJsonAsync("/api/v1/sync/push", new SyncPushRequest
                    {
                        DataEpoch = string.Empty,
                        Upserts = [SyncTestData.New(new Category { Id = Guid.NewGuid(), Designation = "Eilig" })],
                    }, QuizzerApiClient.Json);

                    if (response.IsSuccessStatusCode)
                        Interlocked.Increment(ref accepted);
                }
            })).ToList();

            while (Volatile.Read(ref accepted) < 20)
                await Task.Delay(10);

            var reset = await admin.PostAsJsonAsync(Route, request);
            await stop.CancelAsync();
            await Task.WhenAll(pushes);

            Assert.AreEqual(HttpStatusCode.OK, reset.StatusCode, await reset.Content.ReadAsStringAsync());
            Assert.AreEqual(0, (await ContentRowsAsync()).Count);
        }
    }
}
