using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Transfer.Sync;
using System.Net.Http.Json;

namespace Quizzer.Server.Tests
{
    /// <summary>Antwortzeit und Medienausschnitt im Abgleich (M52): sie kommen an, und Unmögliches kostet nur die Zeile.</summary>
    [TestClass]
    public sealed class ZeitGrenzenTests
    {
        private static async Task<SyncPushResponse> PushAsync(HttpClient client, SyncPushRequest request)
        {
            var response = await client.PostAsJsonAsync("/api/v1/sync/push", request);
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<SyncPushResponse>())!;
        }

        [TestMethod]
        public async Task TimesTravelAndImpossibleOnesAreInvalid()
        {
            await using var factory = ServerTestHost.CreateFactory();
            var (gina, _) = await ServerTestHost.NewMemberAsync(factory, "Gina");
            var set = SyncTestData.NewGame("Zeiten");
            set.Game.AnswerSeconds = Antwortzeit.MaxSeconds;
            set.Question.AnswerSeconds = 0;
            QuestionStepResource Schritt(int start, int ende) => new()
            {
                Id = Guid.NewGuid(), QuestionBaseId = set.Question.Id, ResourceTyp = ResourceType.Audio, ResourceFileName = "lied.mp3",
                MediaStartMs = start, MediaEndMs = ende,
            };
            var gut = Schritt(83_500, 95_000);
            var falsch = new[] { Schritt(-1, 0), Schritt(0, Medienausschnitt.MaxMs + 1) };
            var langesSpiel = new Game { Id = Guid.NewGuid(), Designation = "Zu lang", AnswerSeconds = 601 };

            var push = set.AsNewPush();
            push.Upserts.AddRange([SyncTestData.New(gut), .. falsch.Select(SyncTestData.New), SyncTestData.New(langesSpiel)]);
            var result = await PushAsync(gina, push);

            CollectionAssert.AreEquivalent(
                falsch.Select(s => s.Id).Append(langesSpiel.Id).ToList(),
                result.Rejected.Where(r => r.Reason == SyncRejectReason.Invalid).Select(r => r.Id).ToList(),
                "Abgewiesen: " + string.Join("; ", result.Rejected.Select(r => r.Message)));

            var zeilen = (await gina.GetFromJsonAsync<SyncSnapshot>("/api/v1/sync/snapshot"))!.Rows.ToDictionary(r => r.Id);
            Assert.AreEqual(600, zeilen[set.Game.Id].Values[nameof(Game.AnswerSeconds)].GetInt32());
            Assert.AreEqual(0, zeilen[set.Question.Id].Values[nameof(QuestionBase.AnswerSeconds)].GetInt32());
            Assert.AreEqual(83_500, zeilen[gut.Id].Values[nameof(QuestionStepResource.MediaStartMs)].GetInt32());
            Assert.AreEqual(95_000, zeilen[gut.Id].Values[nameof(QuestionStepResource.MediaEndMs)].GetInt32());
        }
    }
}
