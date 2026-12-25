using Microsoft.EntityFrameworkCore;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Transfer.Sync;
using Quizzer.Logic.Sync;

namespace Quizzer.Server.Sync
{
    /// <summary>
    /// Kategorien löschen (nur der Admin). <c>QuestionBase.CategoryId</c> steht auf CASCADE: eine Frage, die ein anderes Konto
    /// seit dem letzten Abholen hineingelegt hat, ginge sonst samt Schritten und Ergebnissen mit. Gilt deshalb auch für ihn.
    /// </summary>
    internal sealed partial class WriteRules
    {
        internal const string CategoryHasQuestions = "In dieser Kategorie liegen am Server noch Fragen. Bitte erst neu vom Server laden.";

        /// <summary>Die gelöschten Kategorien, in denen nach dem Push noch eine Frage läge.</summary>
        private async Task<List<SyncKey>> CategoriesKeepingQuestionsAsync(
            IReadOnlyCollection<SyncRow> acceptedUpserts, IReadOnlyCollection<SyncKey> deletes, CancellationToken ct)
        {
            var kategorien = deletes.Where(d => d.Type == nameof(Category)).ToList();

            if (kategorien.Count == 0)
                return [];

            var ids = kategorien.Select(k => k.Id).ToList();
            var geloescht = deletes.Where(d => SyncModel.TryGet(d.Type, out var e) && SyncModel.IsQuestion(e)).Select(d => d.Id).ToHashSet();
            var geschrieben = acceptedUpserts
                .Where(r => SyncModel.IsQuestion(SyncModel.Get(r.Type)) && r.Values.ContainsKey(nameof(QuestionBase.CategoryId)) && !geloescht.Contains(r.Id))
                .ToDictionary(r => r.Id, r => GetGuid(r, nameof(QuestionBase.CategoryId)));

            var amServer = await context.QuestionBases.AsNoTracking()
                .Where(q => ids.Contains(q.CategoryId))
                .Select(q => new { q.Id, q.CategoryId }).ToListAsync(ct);

            var gehalten = amServer.Where(q => !geloescht.Contains(q.Id) && !geschrieben.ContainsKey(q.Id)).Select(q => q.CategoryId)
                .Concat(geschrieben.Values)
                .ToHashSet();

            return kategorien.Where(k => gehalten.Contains(k.Id)).ToList();
        }
    }
}
