using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Auth;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Transfer.Server;
using Quizzer.Logic.Context;
using Quizzer.Logic.Sync;
using Quizzer.Server.Auth;
using Quizzer.Server.Einreichung;
using Quizzer.Server.Media;

namespace Quizzer.Server.Sync
{
    /// <summary>
    /// Setzt den Server auf den Auslieferungsstand zurueck (M70): alles, was der Abgleich kennt, dazu Medien und
    /// Einreichungen. Es bleiben das Konto des Admins samt Mitspieler und Zwei-Faktor, auf Wunsch die uebrigen
    /// Konten, sowie Grundtexturen, KI-Einstellungen und das WPF-Paket.
    /// </summary>
    public sealed class DataResetService(
        DataEpochGate gate,
        TwoFactorService twoFactor,
        MediaService media,
        EinreichungSpeicher submissions,
        TimeProvider time,
        ILogger<DataResetService> log)
    {
        public const string WrongCredentials = "Kennwort oder Code stimmt nicht. Es wurde nichts gelöscht.";

        public async Task<(string? Error, ResetDataResponse? Result)> ResetAsync(CurrentAccount current, ResetDataRequest request, CancellationToken ct)
        {
            await using var context = new DataContext();
            var account = await context.Accounts.FirstOrDefaultAsync(a => a.Id == current.AccountId, ct);

            // Die Rolle prueft schon die Route; hier noch einmal am Bestand, weil es kein Zurueck gibt.
            if (account is not { Role: AccountRole.Admin, IsDisabled: false }
                || !AccountService.VerifyPassword(account.PasswordHash, request.Password)
                || !await twoFactor.VerifyAsync(context, account, request.Code, ct))
            {
                log.LogWarning("Zurücksetzen der Daten abgewiesen: Konto {AccountId}", current.AccountId);
                return (WrongCredentials, null);
            }

            using var allein = await gate.EnterResetAsync(ct);

            // Ab hier nicht mehr abbrechen, wenn der Aufrufer die Verbindung verliert.
            var counts = await DeleteRowsAsync(context, account.Id, request.RemoveOtherAccounts);
            var files = await DeleteFilesAsync(current);

            log.LogWarning("Daten zurückgesetzt durch Konto {AccountId}: {Games} Spiele, {Questions} Fragen, {Players} Mitspieler, {Accounts} Konten, {Files} Medien",
                account.Id, counts.Games, counts.Questions, counts.Players, counts.Accounts, files);

            return (null, counts with { MediaFiles = files });
        }

        private async Task<ResetDataResponse> DeleteRowsAsync(DataContext context, Guid keep, bool removeOtherAccounts)
        {
            await using var transaction = await context.Database.BeginTransactionAsync();

            var games = await context.Games.CountAsync();
            var questions = await context.QuestionBases.CountAsync();
            var accounts = removeOtherAccounts ? await context.Accounts.Where(a => a.Id != keep).ExecuteDeleteAsync() : 0;
            var players = 0;

            // Rueckwaerts durch die Rangfolge des Abgleichs: Kinder vor Eltern, abgeleitete Fragen vor QuestionBase.
            // Ein neuer Zeilentyp ist damit von selbst dabei.
            foreach (var entry in SyncModel.Entries.Reverse())
            {
                if (entry.ClrType == typeof(Player))
                    players = await context.Players.Where(p => !context.Accounts.Any(a => a.PlayerId == p.Id)).ExecuteDeleteAsync();
                else
                    await DeleteTableAsync(context, entry.ClrType);
            }

            var state = await context.ServerDataStates.FirstOrDefaultAsync();
            if (state == null)
                context.ServerDataStates.Add(state = new ServerDataState());

            state.DataEpoch = Guid.NewGuid().ToString("N");
            state.ResetAt = time.GetUtcNow();
            state.ResetByAccountId = keep;

            await context.SaveChangesAsync();
            await transaction.CommitAsync();

            return new ResetDataResponse(games, questions, players, accounts, 0);
        }

        /// <summary>ExecuteDelete kann keine Tabellen je Typ (TPT); der Name kommt aus dem Modell, nie von aussen.</summary>
        private static async Task DeleteTableAsync(DataContext context, Type type)
        {
            var entity = context.Model.FindEntityType(type)!;
            var table = context.GetService<ISqlGenerationHelper>().DelimitIdentifier(entity.GetTableName()!, entity.GetSchema());
            await context.Database.ExecuteSqlRawAsync("DELETE FROM " + table);
        }

        /// <summary>
        /// Medien, auf die keine Zeile mehr zeigt, und alle Einreichungen. Die Zeilen sind schon weg: eine Datei, die sich
        /// nicht loeschen laesst, macht das Zuruecksetzen nicht ungeschehen und wird nur gemeldet.
        /// </summary>
        private async Task<int> DeleteFilesAsync(CurrentAccount current)
        {
            var files = 0;

            try
            {
                files = await media.DeleteUnusedAsync(current, CancellationToken.None);
                await submissions.LeereAsync(CancellationToken.None);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                log.LogError(ex, "Nach dem Zurücksetzen ließen sich nicht alle Dateien löschen");
            }

            return files;
        }
    }
}
