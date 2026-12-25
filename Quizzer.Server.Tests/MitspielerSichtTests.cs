using Microsoft.EntityFrameworkCore;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Transfer.Sync;
using System.Net;
using System.Net.Http.Json;

namespace Quizzer.Server.Tests
{
    /// <summary>
    /// M68: Wer nur mitspielt, bekommt Fragen, Zellen, Ergebnisse, eingeloeste Joker und Medien erst, wenn das Spiel gespielt ist -
    /// jede Zelle mit Frage erledigt. Spielleiter und Admin sehen immer alles.
    /// </summary>
    [TestClass]
    public sealed class MitspielerSichtTests
    {
        private const string Kennwort = "Mitglieds-Kennwort-123";

        /// <summary>Ginas Spiel mit zwei Zellen (die erste gespielt), einer leeren Stelle und Bob als Mitspieler.</summary>
        private sealed record Abend(SyncTestData.GameSet Spiel, DefaultQuestion Zweite, GameGridCoordinate ZweiteZelle,
            QuestionStepResource Schritt, QuestionResult Ergebnis, PlayerJoker Joker, PlayerXGame Platz)
        {
            /// <summary>Was Bob vorab nicht sehen darf.</summary>
            public (string Name, Guid Id)[] Geheim =>
            [
                ("erste Frage", Spiel.Question.Id), ("zweite Frage", Zweite.Id), ("Schritt", Schritt.Id), ("erste Zelle", Spiel.Cell.Id),
                ("zweite Zelle", ZweiteZelle.Id), ("Ergebnis", Ergebnis.Id), ("eingeloester Joker", Joker.Id),
            ];
        }

        private static async Task PushAsync(HttpClient client, SyncPushRequest request)
        {
            var response = await client.PostAsJsonAsync("/api/v1/sync/push", request);
            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync());
            var result = (await response.Content.ReadFromJsonAsync<SyncPushResponse>())!;
            Assert.AreEqual(0, result.Rejected.Count, string.Join("; ", result.Rejected.Select(r => r.Message)));
        }

        private static async Task<SyncSnapshot> SnapshotAsync(HttpClient client)
            => (await client.GetFromJsonAsync<SyncSnapshot>("/api/v1/sync/snapshot"))!;

        private static async Task<Abend> AbendAsync(HttpClient gina, Guid bob, Action<Abend>? anpassen = null)
        {
            var spiel = SyncTestData.NewGame("Verdeckt");
            spiel.Cell.IsDone = true;
            var zweite = new DefaultQuestion
            {
                Id = Guid.NewGuid(), Designation = "Zweite", QuestionText = "Noch offen?", CategoryId = spiel.Category.Id, Points = 100,
            };
            var abend = new Abend(spiel, zweite,
                new GameGridCoordinate { Id = Guid.NewGuid(), GameId = spiel.Game.Id, QuestionBaseId = zweite.Id, X = 1, Y = 0 },
                new QuestionStepResource { Id = Guid.NewGuid(), QuestionBaseId = zweite.Id, ResourceFileName = $"sicht_{Guid.NewGuid():N}.png", Designation = "Bild" },
                new QuestionResult
                {
                    Id = Guid.NewGuid(), GameId = spiel.Game.Id, GameGridCoordinateId = spiel.Cell.Id, QuestionBaseId = spiel.Question.Id,
                    PlayerId = bob, Score = 100, RightCount = 1,
                },
                new PlayerJoker { Id = Guid.NewGuid(), GameId = spiel.Game.Id, PlayerId = bob, Kind = JokerKind.Double, GrantedAt = DateTimeOffset.UtcNow,
                    GameGridCoordinateId = spiel.Cell.Id, RedeemedAt = DateTimeOffset.UtcNow },
                new PlayerXGame { Id = Guid.NewGuid(), GameId = spiel.Game.Id, PlayerId = bob });
            anpassen?.Invoke(abend);

            var leer = new GameGridCoordinate { Id = Guid.NewGuid(), GameId = spiel.Game.Id, X = 2, Y = 0 };
            await PushAsync(gina, new SyncPushRequest
            {
                Upserts = [.. new object[]
                {
                    spiel.Category, spiel.Question, zweite, abend.Schritt, spiel.Game, spiel.Cell, abend.ZweiteZelle, leer,
                    abend.Platz, abend.Ergebnis, abend.Joker,
                }.Select(SyncTestData.New)],
            });

            return abend;
        }

        private static async Task ZweiteZelleAsync(HttpClient gina, Abend abend, bool gespielt)
        {
            var hash = (await SnapshotAsync(gina)).Rows.Single(r => r.Id == abend.ZweiteZelle.Id).Hash;
            abend.ZweiteZelle.IsDone = gespielt;
            await PushAsync(gina, new SyncPushRequest { Upserts = [SyncTestData.Changed(abend.ZweiteZelle, hash)] });
        }

        private static string Fehlend(Abend abend, SyncSnapshot stand)
            => string.Join(", ", abend.Geheim.Where(g => stand.Rows.All(r => r.Id != g.Id)).Select(g => g.Name));

        private static string Sichtbar(Abend abend, SyncSnapshot stand)
            => string.Join(", ", abend.Geheim.Where(g => stand.Rows.Any(r => r.Id == g.Id)).Select(g => g.Name));

        [TestMethod]
        public async Task AFellowPlayerGetsTheBoardOnlyOnceEveryQuestionIsPlayed()
        {
            await using var factory = ServerTestHost.CreateFactory();
            var (gina, _) = await ServerTestHost.NewMemberAsync(factory, "Gina");
            var (bob, bobTokens) = await ServerTestHost.NewMemberAsync(factory, "Bob");
            var admin = ServerTestHost.Authorized(factory, await ServerTestHost.LoginAsync(factory.CreateClient(), ServerTestHost.AdminUser, ServerTestHost.AdminPassword));

            var abend = await AbendAsync(gina, bobTokens.Account.PlayerId);
            var medium = "/api/v1/media/content?path=Resources/" + abend.Schritt.ResourceFileName;
            Assert.AreEqual(HttpStatusCode.Created, (await gina.PutAsync(medium, new ByteArrayContent([1, 2, 3]))).StatusCode);

            var vorher = await SnapshotAsync(bob);
            Assert.AreEqual("", Sichtbar(abend, vorher), "Bob sieht das vor dem Spielende.");
            Assert.IsTrue(vorher.Rows.Any(r => r.Id == abend.Spiel.Game.Id), "Das Spiel selbst muss Bob weiter sehen.");
            Assert.IsTrue(vorher.Rows.Any(r => r.Id == abend.Platz.Id), "Seinen Platz muss Bob weiter sehen.");
            Assert.AreNotEqual(HttpStatusCode.OK, (await bob.GetAsync(medium)).StatusCode, "Bob bekommt das Bild vor dem Spielende.");

            Assert.AreEqual("", Fehlend(abend, await SnapshotAsync(gina)), "Der Spielleiterin fehlt etwas.");
            Assert.AreEqual("", Fehlend(abend, await SnapshotAsync(admin)), "Dem Admin fehlt etwas.");

            await ZweiteZelleAsync(gina, abend, gespielt: true);

            Assert.AreEqual("", Fehlend(abend, await SnapshotAsync(bob)), "Nach dem Spielende fehlt Bob etwas - die leere Rasterstelle zaehlt nicht.");
            Assert.AreEqual(HttpStatusCode.OK, (await bob.GetAsync(medium)).StatusCode, "Nach dem Spielende fehlt Bob das Bild.");
        }

        /// <summary>Geteilte Fragen bleiben sichtbar wie bisher - nur dass sie in diesem Spiel stecken, erfaehrt Bob nicht.</summary>
        [TestMethod]
        public async Task ASharedQuestionStaysVisibleButNotItsCell()
        {
            await using var factory = ServerTestHost.CreateFactory();
            var (gina, _) = await ServerTestHost.NewMemberAsync(factory, "Gina");
            var (bob, bobTokens) = await ServerTestHost.NewMemberAsync(factory, "Bob");

            var abend = await AbendAsync(gina, bobTokens.Account.PlayerId, a => a.Zweite.IsShared = true);

            Assert.AreEqual("zweite Frage, Schritt", Sichtbar(abend, await SnapshotAsync(bob)));
        }

        /// <summary>
        /// Der Rechner eines Mitspielers, der die Fragen schon hat (Stand vor M68, oder das Spiel wird wieder geoeffnet):
        /// das naechste Abholen raeumt sie weg, ohne dass etwas als offene Aenderung zurueckbleibt.
        /// </summary>
        [TestMethod]
        public async Task QuestionsAlreadyOnTheFellowsMachineDisappearWithTheNextPull()
        {
            await using var factory = ServerTestHost.CreateFactory();
            var (gina, _) = await ServerTestHost.NewMemberAsync(factory, "Gina");
            var (_, bobTokens) = await ServerTestHost.NewMemberAsync(factory, "Bob");
            var abend = await AbendAsync(gina, bobTokens.Account.PlayerId, a => a.ZweiteZelle.IsDone = true);

            await using var pc = await ClientHarness.CreateAsync(factory, "Mitspieler");
            await pc.Api.LoginAsync(bobTokens.Account.UserName, Kennwort);
            await pc.Sync.PullAsync();
            await using (var lokal = pc.Local())
                Assert.IsTrue(await lokal.QuestionBases.AnyAsync(q => q.Id == abend.Zweite.Id), "Kontrolle: Bobs Rechner hatte die Frage nie.");

            await ZweiteZelleAsync(gina, abend, gespielt: false);
            await pc.Sync.PullAsync();

            await using (var lokal = pc.Local())
            {
                Assert.IsFalse(await lokal.QuestionBases.AnyAsync(q => q.Id == abend.Zweite.Id || q.Id == abend.Spiel.Question.Id), "Eine Frage blieb liegen.");
                Assert.IsFalse(await lokal.QuestionStepResources.AnyAsync(s => s.Id == abend.Schritt.Id), "Der Schritt blieb liegen.");
                Assert.IsFalse(await lokal.GameGridCoordinates.AnyAsync(c => c.GameId == abend.Spiel.Game.Id), "Eine Zelle blieb liegen.");
                Assert.IsTrue(await lokal.Games.AnyAsync(g => g.Id == abend.Spiel.Game.Id), "Das Spiel selbst muss bleiben.");
            }

            Assert.AreEqual(0, await pc.Sync.CountPendingAsync(), "Das Wegraeumen gilt als eigene Aenderung - der naechste Push loeschte beim Spielleiter.");
        }
    }
}
