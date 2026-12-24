using Quizzer.DataModels.Enumerations;
using System.Security.Claims;

namespace Quizzer.Server.Auth
{
    /// <summary>Wer gerade fragt - aus den Ansprueche des geprueften Ausweises.</summary>
    public sealed record CurrentAccount(Guid AccountId, Guid PlayerId, AccountRole Role)
    {
        public const string PlayerIdClaim = "player_id";

        public const string RoleClaim = "role";

        /// <summary>Ob das Konto beim Ausstellen TOTP eingeschaltet hatte (M36 A5).</summary>
        public const string TotpClaim = "totp";

        /// <summary>
        /// Mit Wiederherstellungscode angemeldet, waehrend das TOTP-Geheimnis unlesbar war (F-M36-08): darf neu
        /// einrichten. Ein erneuerter Ausweis traegt ihn nicht - ein alter Erneuerungsschluessel genuegt also nie.
        /// </summary>
        public const string TotpRenewalClaim = "totp_renewal";

        public bool IsAdmin => Role == AccountRole.Admin;

        public static bool HasTotp(ClaimsPrincipal user) => user.FindFirstValue(TotpClaim) == "true";

        public static bool MayRenewTotp(ClaimsPrincipal user) => user.FindFirstValue(TotpRenewalClaim) == "true";

        public static CurrentAccount From(ClaimsPrincipal user)
        {
            var accountId = Guid.Parse(user.FindFirstValue("sub")
                ?? user.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? throw new InvalidOperationException("Ausweis ohne Konto."));

            var playerId = Guid.Parse(user.FindFirstValue(PlayerIdClaim)
                ?? throw new InvalidOperationException("Ausweis ohne Mitspieler."));

            var role = Enum.Parse<AccountRole>(user.FindFirstValue(RoleClaim) ?? nameof(AccountRole.Member));

            return new CurrentAccount(accountId, playerId, role);
        }
    }
}
