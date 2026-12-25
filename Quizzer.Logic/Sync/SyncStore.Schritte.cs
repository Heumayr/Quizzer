using Microsoft.EntityFrameworkCore;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;

namespace Quizzer.Logic.Sync
{
    public sealed partial class SyncStore
    {
        /// <summary>
        /// Prüft die schon geprüften Schritte einer Frage noch einmal, bevor deren Umwandlung sie vergisst, und hält sie bis zum
        /// Ende der Transaktion (P9-3). Danach liest das Einspielen sie frisch - ihre RowVersion aus der Prüfung hielte eine
        /// Änderung dazwischen nicht mehr auf. Zuerst die Basiszeile, wie die Umwandlung selbst, sonst sperrten zwei Wege in
        /// entgegengesetzter Reihenfolge.
        /// </summary>
        private async Task HoldCheckedStepsAsync(Guid questionId, CancellationToken cancellationToken)
        {
            var geprueft = context.ChangeTracker.Entries<QuestionStepResource>()
                .Where(e => e.Entity.QuestionBaseId == questionId)
                .ToDictionary(e => e.Entity.Id, e => e.OriginalValues.GetValue<byte[]?>(nameof(ModelBase.RowVersion)));

            if (geprueft.Count == 0)
                return;

            // UPDLOCK liest den letzten festgeschriebenen Stand statt der Momentaufnahme und wartet auf laufende Schreiber.
            await context.Database.ExecuteSqlAsync(
                $"SELECT [Id] FROM [question].[QuestionBase] WITH (UPDLOCK) WHERE [Id] = {questionId}", cancellationToken);

            var jetzt = await context.QuestionStepResources
                .FromSql($"SELECT * FROM [question].[QuestionStepResource] WITH (UPDLOCK) WHERE [QuestionBaseId] = {questionId}")
                .AsNoTracking()
                .ToDictionaryAsync(s => s.Id, s => s.RowVersion, cancellationToken);

            foreach (var (id, version) in geprueft)
            {
                if (!jetzt.TryGetValue(id, out var aktuell) || version == null || aktuell == null || !aktuell.AsSpan().SequenceEqual(version))
                    throw new DbUpdateConcurrencyException($"Der Schritt {id} wurde seit der Prüfung geändert - seine Frage wird nicht umgewandelt.");
            }
        }
    }
}
