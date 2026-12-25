using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Transfer.Sync;
using Quizzer.Logic.Sync;
using System.Net;

namespace Quizzer.Client
{
    /// <summary>
    /// Der Admin hat eine Kategorie zusammengeführt oder entfernt, während hier neue Fragen darin entstanden. Der Server kann
    /// sie dann nicht speichern (409), und das nächste Abholen nähme sie mit der Kategorie auch hier weg. Deshalb geht der
    /// Push noch einmal hinaus, mit den Kategorien seiner Fragen dabei: gibt es sie am Server, ändert das nichts, fehlt eine,
    /// entsteht sie neu.
    /// </summary>
    internal static class Kategorienachschub
    {
        /// <summary>Die Antwort des zweiten Versuchs, oder <c>null</c>, wenn er nichts beizutragen hat oder auch scheitert.</summary>
        public static async Task<SyncPushResponse?> PushAsync(QuizzerApiClient api, SyncPushRequest request, IReadOnlyList<SyncRow> local, CancellationToken ct)
        {
            var nachschub = Fehlende(request, local);

            if (nachschub.Count == 0)
                return null;

            try
            {
                var antwort = await api.PushAsync(new SyncPushRequest { DataEpoch = request.DataEpoch, Upserts = [.. nachschub, .. request.Upserts], Deletes = request.Deletes }, ct);

                // Am Server umbenannt: abgewiesen, aber nichts, was hier jemand geändert hätte.
                var ids = nachschub.Select(u => u.Row.Id).ToHashSet();
                antwort.Rejected.RemoveAll(r => r.Type == nameof(Category) && ids.Contains(r.Id));

                return antwort;
            }
            catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
            {
                return null;
            }
        }

        /// <summary>Die Kategorien der mitgeschickten Fragen, soweit sie nicht selbst schon im Push stehen.</summary>
        internal static List<SyncUpsert> Fehlende(SyncPushRequest request, IReadOnlyList<SyncRow> local)
        {
            var gebraucht = request.Upserts
                .Where(u => SyncModel.TryGet(u.Row.Type, out var e) && SyncModel.IsQuestion(e))
                .Select(u => u.Row.Values.TryGetValue(nameof(QuestionBase.CategoryId), out var id) && id.TryGetGuid(out var guid) ? guid : Guid.Empty)
                .ToHashSet();

            var dabei = request.Upserts.Select(u => u.Row.Key).Concat(request.Deletes.Select(d => d.Key)).ToHashSet();

            return local
                .Where(r => r.Type == nameof(Category) && gebraucht.Contains(r.Id) && !dabei.Contains(r.Key))
                .Select(r => new SyncUpsert { Row = r })
                .ToList();
        }
    }
}
