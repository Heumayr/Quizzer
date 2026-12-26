using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Quizzer.DataModels.Models.Auth;
using Quizzer.DataModels.Transfer.Server;
using Quizzer.Server.Infrastructure;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace Quizzer.Server.Auth
{
    /// <summary>
    /// Stellt Ausweise aus. Der Zugangsausweis ist ein kurzlebiges JWT (HS256), der
    /// Erneuerungsschluessel 32 Zufallsbyte, von denen nur der SHA-256 gespeichert wird.
    /// </summary>
    public sealed class TokenService
    {
        /// <summary>Empfaenger der Browsersitzung (M52) - ein anderer als der des WPF, damit keiner den Ausweis des anderen annimmt.</summary>
        public const string WebAudience = "quizzer-web";

        /// <summary>Kennung der Browsersitzung: der Hash ihres Erneuerungsschluessels.</summary>
        public const string WebSessionClaim = "sid";

        /// <summary>Empfaenger des Zwischenausweises zwischen Kennwort und zweitem Schritt (M73) - er oeffnet fuer sich nichts.</summary>
        public const string StepAudience = "quizzer-web-schritt";

        /// <summary>Bindet den Zwischenausweis eines Kontos mit TOTP an das Kennwort, mit dem er entstand.</summary>
        public const string PasswordStateClaim = "pwd";

        private static readonly TimeSpan WebSessionLifetime = TimeSpan.FromHours(12);

        private static readonly TimeSpan StepLifetime = TimeSpan.FromMinutes(10);

        private static readonly string[] SessionClaimNames =
        [
            JwtRegisteredClaimNames.Sub, JwtRegisteredClaimNames.Name, WebSessionClaim,
            CurrentAccount.PlayerIdClaim, CurrentAccount.RoleClaim, CurrentAccount.TotpClaim,
        ];

        private readonly JwtOptions options;

        public TokenService(IOptions<ServerOptions> options, TimeProvider time)
        {
            this.time = time;
            this.options = options.Value.Jwt;
            SigningKey = new SymmetricSecurityKey(LoadKey(this.options));
        }

        private readonly TimeProvider time;

        public SymmetricSecurityKey SigningKey { get; }

        public JwtOptions Options => options;

        public (string Token, DateTimeOffset ExpiresAt) CreateAccessToken(Account account, string playerName, DateTimeOffset now, bool totpRenewal = false)
        {
            var expires = now + options.AccessTokenLifetime;

            var claims = new List<Claim>
            {
                new(JwtRegisteredClaimNames.Sub, account.Id.ToString()),
                new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
                new(JwtRegisteredClaimNames.Name, account.UserName),
                new(CurrentAccount.PlayerIdClaim, account.PlayerId.ToString()),
                new(CurrentAccount.RoleClaim, account.Role.ToString()),
                new(CurrentAccount.TotpClaim, account.TotpEnabled ? "true" : "false"),
                new("player_name", playerName),
            };

            if (totpRenewal)
                claims.Add(new(CurrentAccount.TotpRenewalClaim, "true"));

            return (Write(claims, options.Audience, now, expires), expires);
        }

        /// <summary>
        /// Der Ausweis der Browsersitzung (M52). Er gilt nur, solange die Zeile zu <see cref="WebSessionClaim"/> in
        /// <c>RefreshTokens</c> nicht widerrufen ist (<see cref="WebLoginService.IsWebSessionActiveAsync"/>).
        /// </summary>
        public (string Token, DateTimeOffset ExpiresAt) CreateWebToken(TokenResponse issued)
            => WriteFor(SessionClaims(issued), WebAudience, WebSessionLifetime);

        /// <summary>Macht aus dem Zwischenausweis eines Kontos ohne TOTP die Sitzung, die er schon traegt (M73).</summary>
        public (string Token, DateTimeOffset ExpiresAt) CreateWebToken(ClaimsPrincipal step)
            => step.FindFirstValue(WebSessionClaim) is { Length: > 0 }
                ? WriteFor([.. SessionClaimNames.Select(name => new Claim(name, step.FindFirstValue(name) ?? string.Empty))], WebAudience, WebSessionLifetime)
                : throw new InvalidOperationException("Dieser Zwischenausweis traegt keine Sitzung.");

        /// <summary>Zwischenausweis ohne TOTP (M73): die ausgestellte Sitzung, noch nicht ausgehaendigt.</summary>
        public (string Token, DateTimeOffset ExpiresAt) CreateStepToken(TokenResponse issued)
            => WriteFor(SessionClaims(issued), StepAudience, StepLifetime);

        /// <summary>Zwischenausweis mit TOTP (M73): nur Konto und Kennwortstand - die Sitzung entsteht erst mit dem Code.</summary>
        public (string Token, DateTimeOffset ExpiresAt) CreateStepToken(Guid accountId, string passwordState)
            => WriteFor(
            [
                new(JwtRegisteredClaimNames.Sub, accountId.ToString()),
                new(CurrentAccount.TotpClaim, "true"),
                new(PasswordStateClaim, passwordState),
            ], StepAudience, StepLifetime);

        /// <summary>Der gepruefte Zwischenausweis; <c>null</c>, wenn er fehlt, abgelaufen ist oder fuer etwas anderes ausgestellt wurde.</summary>
        public ClaimsPrincipal? ReadStepToken(string? token)
        {
            if (string.IsNullOrEmpty(token))
                return null;

            try
            {
                return new JwtSecurityTokenHandler { MapInboundClaims = false }.ValidateToken(token, ValidationParameters(StepAudience), out _);
            }
            catch (Exception e) when (e is SecurityTokenException or ArgumentException)
            {
                return null;
            }
        }

        private static List<Claim> SessionClaims(TokenResponse issued) =>
        [
            new(JwtRegisteredClaimNames.Sub, issued.Account.AccountId.ToString()),
            new(JwtRegisteredClaimNames.Name, issued.Account.UserName),
            new(WebSessionClaim, HashRefreshToken(issued.RefreshToken)),
            new(CurrentAccount.PlayerIdClaim, issued.Account.PlayerId.ToString()),
            new(CurrentAccount.RoleClaim, issued.Account.Role.ToString()),
            new(CurrentAccount.TotpClaim, issued.Account.TotpEnabled ? "true" : "false"),
        ];

        private (string Token, DateTimeOffset ExpiresAt) WriteFor(List<Claim> claims, string audience, TimeSpan lifetime)
        {
            var now = time.GetUtcNow();
            var expires = now + lifetime;
            return (Write(claims, audience, now, expires), expires);
        }

        private string Write(List<Claim> claims, string audience, DateTimeOffset now, DateTimeOffset expires)
        {
            var descriptor = new SecurityTokenDescriptor
            {
                Issuer = options.Issuer,
                Audience = audience,
                Subject = new ClaimsIdentity(claims),
                NotBefore = now.UtcDateTime,
                IssuedAt = now.UtcDateTime,
                Expires = expires.UtcDateTime,
                SigningCredentials = new SigningCredentials(SigningKey, SecurityAlgorithms.HmacSha256),
            };

            // Ohne MapInboundClaims/Outbound-Zuordnung: die Anspruchsnamen stehen im Ausweis genau so,
            // wie sie hier heissen - sub, name, role, player_id.
            var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
            handler.OutboundClaimTypeMap.Clear();
            return handler.WriteToken(handler.CreateToken(descriptor));
        }

        public static string NewRefreshToken() => Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));

        public static string HashRefreshToken(string token)
            => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

        public TokenValidationParameters ValidationParameters(string? audience = null) => new()
        {
            ValidateIssuer = true,
            ValidIssuer = options.Issuer,
            ValidateAudience = true,
            ValidAudience = audience ?? options.Audience,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = SigningKey,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = JwtRegisteredClaimNames.Name,
            RoleClaimType = CurrentAccount.RoleClaim,
        };

        private static byte[] LoadKey(JwtOptions options)
        {
            var text = options.SigningKey;

            if (string.IsNullOrWhiteSpace(text) && !string.IsNullOrWhiteSpace(options.SigningKeyFile))
                text = File.ReadAllText(options.SigningKeyFile).Trim();

            if (string.IsNullOrWhiteSpace(text))
            {
                throw new InvalidOperationException(
                    "Kein Signierschlüssel. Setze Quizzer__Jwt__SigningKey (Base64, mindestens 32 Byte) "
                    + "oder Quizzer__Jwt__SigningKeyFile.");
            }

            byte[] key;
            try
            {
                key = Convert.FromBase64String(text);
            }
            catch (FormatException ex)
            {
                throw new InvalidOperationException("Der Signierschlüssel ist kein Base64.", ex);
            }

            if (key.Length < 32)
                throw new InvalidOperationException("Der Signierschlüssel muss mindestens 32 Byte lang sein.");

            return key;
        }
    }
}
