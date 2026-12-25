using Microsoft.EntityFrameworkCore;
using Quizzer.DataModels.Transfer.Sync;
using Quizzer.Logic.Sync;
using Quizzer.Server.Auth;

namespace Quizzer.Server.Sync
{
    /// <summary>Alles, was ein Konto sehen darf, als eine Liste von Zeilen.</summary>
    public sealed class SnapshotService(TimeProvider time)
    {
        public async Task<SyncSnapshot> CreateAsync(CurrentAccount account, CancellationToken ct)
        {
            await using var store = new SyncStore();
            var context = store.Context;

            // Vor den Zeilen: wird waehrenddessen zurueckgesetzt, traegt der Client den alten Stand und holt neu ab (M64).
            var epoch = await DataEpochGate.CurrentAsync(context, ct);

            var games = Visibility.GameIds(context, account);
            var boards = Visibility.BoardGameIds(context, account);
            var questions = Visibility.QuestionIds(context, account);

            var rows = new List<SyncRow>();

            await store.AddAsync(rows, context.Categories, ct);
            await store.AddAsync(rows, context.GameThemes, ct);
            await store.AddAsync(rows, context.Players, ct);
            await store.AddAsync(rows, context.QuestionBases.Where(q => questions.Contains(q.Id)), ct);
            await store.AddAsync(rows, context.QuestionStepResources.Where(s => questions.Contains(s.QuestionBaseId)), ct);
            await store.AddAsync(rows, context.Games.Where(g => games.Contains(g.Id)), ct);
            await store.AddAsync(rows, context.Headers.Where(h => games.Contains(h.GameId)), ct);
            await store.AddAsync(rows, context.GameGridCoordinates.Where(c => boards.Contains(c.GameId)), ct);
            await store.AddAsync(rows, context.GameTeams.Where(t => games.Contains(t.GameId)), ct);
            await store.AddAsync(rows, context.PlayerXGames.Where(x => games.Contains(x.GameId)), ct);
            await store.AddAsync(rows, context.QuestionResults.Where(r => boards.Contains(r.GameId)), ct);
            // Ein eingeloester Joker zeigt auf seine Zelle - ohne sie liesse er sich nicht einspielen.
            await store.AddAsync(rows, context.PlayerJokers.Where(j => games.Contains(j.GameId)
                && (j.GameGridCoordinateId == null || boards.Contains(j.GameId))), ct);

            return new SyncSnapshot { DataEpoch = epoch, CreatedAt = time.GetUtcNow(), Rows = rows };
        }
    }
}
