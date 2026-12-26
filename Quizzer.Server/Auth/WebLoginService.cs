using Microsoft.EntityFrameworkCore;
using Quizzer.DataModels.Models.Auth;
using Quizzer.DataModels.Transfer.Server;
using Quizzer.Logic.Context;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace Quizzer.Server.Auth
{
    /// <summary>
    /// Die Browser-Anmeldung in zwei Schritten (M73) und ihre Sitzung (M52): erst Name und Kennwort, dann der Code -
    /// oder, ohne eingerichtetes TOTP, das Einrichten. Zwischen den Schritten steht nur der Zwischenausweis.
    /// </summary>
    public sealed class WebLoginService(AccountService accounts, TimeProvider time)
    {
        /// <summary>Das Kennwort stimmt. <see cref="Issued"/> nur ohne TOTP: die Sitzung ist ausgestellt, aber noch nicht ausgehaendigt.</summary>
        public sealed record PasswordStep(Guid AccountId, TokenResponse? Issued, string PasswordState);

        /// <summary>Erster Schritt, ueber denselben Weg wie jede Anmeldung - Sperre, Zaehlung und gleiche Laufzeit inbegriffen.</summary>
        public async Task<PasswordStep?> CheckPasswordAsync(string? userName, string? password, CancellationToken ct)
        {
            var result = await accounts.LoginAsync(userName, password, totpCode: null, ct);

            if (result.Tokens is { } issued)
                return new PasswordStep(issued.Account.AccountId, issued, string.Empty);

            if (!result.TotpRequired)
                return null;

            await using var context = new DataContext();
            var normalized = Account.Normalize(userName);
            var account = await context.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.NormalizedUserName == normalized, ct);
            return account == null ? null : new PasswordStep(account.Id, null, PasswordState(account));
        }

        /// <summary>
        /// Zweiter Schritt eines Kontos mit TOTP. Ein falscher Code zaehlt zur Sperre wie ein falsches Kennwort; ein
        /// seither geaendertes Kennwort entwertet den Zwischenausweis.
        /// </summary>
        public async Task<TokenResponse?> CompleteWithCodeAsync(Guid accountId, string? passwordState, string? code, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(code))
                return null;

            var now = time.GetUtcNow();
            await using var context = new DataContext();
            var account = await context.Accounts.Include(a => a.Player).FirstOrDefaultAsync(a => a.Id == accountId, ct);

            if (account == null || !account.TotpEnabled || PasswordState(account) != passwordState
                || account.IsDisabled || (account.LockedUntil is { } until && until > now))
                return null;

            return (await accounts.CompleteAsync(context, account, code, now, ct)).Tokens;
        }

        /// <summary>
        /// Ob die Browsersitzung noch gilt (M52). Sie haengt an ihrer Zeile in <c>RefreshTokens</c>: alles, was
        /// Sitzungen widerruft (Abmelden, neues Kennwort, Sperre, Zwei-Faktor), beendet auch sie.
        /// </summary>
        public async Task<bool> IsWebSessionActiveAsync(ClaimsPrincipal user, CancellationToken ct)
        {
            var current = CurrentAccount.From(user);
            var totp = CurrentAccount.HasTotp(user);
            var session = user.FindFirstValue(TokenService.WebSessionClaim);

            await using var context = new DataContext();
            return await context.RefreshTokens.AsNoTracking()
                .AnyAsync(t => t.TokenHash == session && t.AccountId == current.AccountId && t.RevokedAt == null
                    && !t.Account.IsDisabled && t.Account.Role == current.Role && t.Account.TotpEnabled == totp, ct);
        }

        public Task EndWebSessionAsync(ClaimsPrincipal user, CancellationToken ct)
            => accounts.RevokeSessionAsync(CurrentAccount.From(user).AccountId, user.FindFirstValue(TokenService.WebSessionClaim), ct);

        /// <summary>Aendert sich mit dem Kennwort; der Hash selbst steht in keinem Ausweis.</summary>
        internal static string PasswordState(Account account)
            => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(account.PasswordHash)))[..16];
    }
}
