using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Quizzer.Server.Auth;
using Quizzer.Server.Infrastructure;
using System.Text.RegularExpressions;

namespace Quizzer.Server.Web
{
    /// <summary>
    /// Anmeldung im Browser mit dem Quizzer-Konto (M52), gemeinsam fuer alle Seiten des Servers. Ein eigenes Schema
    /// neben dem des WPF: das Cookie gilt nie unter <c>/api/v1</c>, der Ausweis des WPF nie fuer eine Seite. Die
    /// Sitzung haengt an der Zeile in <c>RefreshTokens</c> - Abmelden, Sperren und Kennwortwechsel beenden sie sofort.
    /// Hier steht der erste Schritt (Name und Kennwort); der zweite ist <see cref="WebZweiFaktor"/> (M73).
    /// </summary>
    public static partial class WebAnmeldung
    {
        /// <summary>Name von Schema und Richtlinie: <c>.RequireAuthorization(WebAnmeldung.Richtlinie)</c>.</summary>
        public const string Richtlinie = "web";

        public const string AnmeldenPfad = "/anmelden";

        public const string AbmeldenPfad = "/abmelden";

        /// <summary>Das Praefix verlangt vom Browser Secure, Path=/ und keine Domain.</summary>
        public const string CookieName = "__Host-quizzer";

        internal const string Fehlgeschlagen = "Benutzername oder Kennwort falsch.";

        /// <summary>Nur schlichte Pfade auf diesem Server; <c>//fremd</c> oder <c>/\fremd</c> waeren fremde Adressen.</summary>
        [GeneratedRegex(@"^/[A-Za-z0-9_-]+(/[A-Za-z0-9_-]+)*\z")]
        private static partial Regex ZielMuster();

        public static void ConfigureServices(IServiceCollection services)
        {
            services.AddSingleton<WebLoginService>();
            services.AddAuthentication().AddJwtBearer(Richtlinie, _ => { });

            services.AddOptions<JwtBearerOptions>(Richtlinie)
                .Configure<TokenService, WebLoginService>((jwt, tokens, login) =>
                {
                    jwt.MapInboundClaims = false;
                    jwt.TokenValidationParameters = tokens.ValidationParameters(TokenService.WebAudience);
                    jwt.Events = new JwtBearerEvents
                    {
                        OnMessageReceived = context =>
                        {
                            // Ohne Cookie ausdruecklich Schluss - sonst laese das Schema den Authorization-Kopf.
                            if (context.Request.Cookies[CookieName] is { Length: > 0 } ausweis)
                                context.Token = ausweis;
                            else
                                context.NoResult();
                            return Task.CompletedTask;
                        },
                        OnTokenValidated = async context =>
                        {
                            if (!await login.IsWebSessionActiveAsync(context.Principal!, context.HttpContext.RequestAborted))
                                context.Fail("Sitzung beendet, Konto gesperrt oder geändert.");
                        },
                        OnChallenge = context =>
                        {
                            context.HandleResponse();
                            context.Response.Redirect($"{AnmeldenPfad}?zu={Uri.EscapeDataString(context.Request.Path)}");
                            return Task.CompletedTask;
                        },
                        // Ein Admin ohne TOTP (Sitzung von vor M73): neu anmelden, der zweite Schritt fuehrt zum Einrichten.
                        OnForbidden = context =>
                        {
                            context.Response.Redirect($"{AnmeldenPfad}?zu={Uri.EscapeDataString(context.Request.Path)}");
                            return Task.CompletedTask;
                        },
                    };
                });

            // Mit TOTP-Pflicht fuer Admins wie an der API (F-M36-02): eingerichtet wird im zweiten Schritt der Anmeldung.
            services.AddAuthorizationBuilder()
                .AddPolicy(Richtlinie, p => p.AddAuthenticationSchemes(Richtlinie).RequireAuthenticatedUser().AddRequirements(new TotpForAdminRequirement()));
        }

        public static void Map(WebApplication app)
        {
            app.MapGet(AnmeldenPfad, (string? zu) => Formular(zu)).AllowAnonymous();

            app.MapPost(AnmeldenPfad, AnmeldenAsync)
                .AllowAnonymous()
                .RequireRateLimiting(ServerSetup.AuthRateLimit)
                .WithMetadata(new RequestSizeLimitAttribute(16 * 1024))
                .AddEndpointFilter(NurEigeneHerkunft);

            app.MapPost(AbmeldenPfad, async (HttpContext http, WebLoginService login, CancellationToken ct) =>
            {
                await login.EndWebSessionAsync(http.User, ct);
                http.Response.Cookies.Delete(CookieName, CookieAngaben());
                return new SeeOther(AnmeldenPfad);
            })
                .RequireAuthorization(Richtlinie)
                .AddEndpointFilter(NurEigeneHerkunft);

            WebZweiFaktor.Map(app);
        }

        /// <summary>
        /// Schutz vor untergeschobenen Formularen (CSRF), neben <c>SameSite=Lax</c>. Der Browser setzt
        /// <c>Sec-Fetch-Site</c> selbst, eine fremde Seite kann ihn nicht faelschen. Kein Antiforgery-Token: dessen
        /// Schluessel laege im nur lesbaren Container im Speicher, und jeder Neustart entwertete offene Formulare.
        /// </summary>
        public static async ValueTask<object?> NurEigeneHerkunft(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
        {
            var request = context.HttpContext.Request;
            var herkunft = request.Headers["Sec-Fetch-Site"].ToString();

            var eigen = herkunft.Length > 0
                ? herkunft is "same-origin" or "none"
                : Uri.TryCreate(request.Headers.Origin.ToString(), UriKind.Absolute, out var origin)
                    && string.Equals(origin.Authority, request.Host.Value, StringComparison.OrdinalIgnoreCase);

            return eigen
                ? await next(context)
                : WebSeite.Ergebnis("Nicht möglich", "<p>Dieses Formular kam nicht von dieser Seite. Bitte lade sie neu.</p>",
                    status: StatusCodes.Status403Forbidden);
        }

        /// <summary>
        /// Erster Schritt: nur Name und Kennwort. Wer besteht, bekommt keinen Zugang, sondern den Zwischenausweis fuer
        /// den zweiten Schritt - auch ein Konto ohne TOTP, dem dort das Einrichten angeboten wird.
        /// </summary>
        private static async Task<IResult> AnmeldenAsync(HttpContext http, WebLoginService login, TokenService tokens, CancellationToken ct)
        {
            if (!http.Request.HasFormContentType)
                return Results.BadRequest();

            var form = await http.Request.ReadFormAsync(ct);
            var (name, ziel) = (form["name"].ToString(), form["zu"].ToString());

            if (await login.CheckPasswordAsync(name, form["kennwort"].ToString(), ct) is not { } bestanden)
                return Formular(ziel, name, Fehlgeschlagen, StatusCodes.Status401Unauthorized);

            var (ausweis, ablauf) = bestanden.Issued is { } ausgestellt
                ? tokens.CreateStepToken(ausgestellt)
                : tokens.CreateStepToken(bestanden.AccountId, bestanden.PasswordState);

            var angaben = CookieAngaben();
            angaben.Expires = ablauf;
            http.Response.Cookies.Append(WebZweiFaktor.SchrittCookie, ausweis, angaben);

            return Weiter(bestanden.Issued == null ? WebZweiFaktor.CodePfad : WebZweiFaktor.EinrichtenPfad, ziel);
        }

        internal static string Ziel(string? zu) => zu != null && ZielMuster().IsMatch(zu) ? zu : DownloadSeite.Pfad;

        /// <summary>Zu einem Schritt der Anmeldung; das Ziel danach reist geprueft mit.</summary>
        internal static IResult Weiter(string schritt, string? zu) => new SeeOther($"{schritt}?zu={Uri.EscapeDataString(Ziel(zu))}");

        /// <summary>Haendigt die Sitzung aus; der Zwischenausweis hat ausgedient.</summary>
        internal static void SitzungSetzen(HttpContext http, (string Token, DateTimeOffset ExpiresAt) sitzung)
        {
            // Der Erneuerungsschluessel selbst bleibt am Server: im Cookie steht nur sein Hash als Sitzungskennung.
            var angaben = CookieAngaben();
            angaben.Expires = sitzung.ExpiresAt;
            http.Response.Cookies.Append(CookieName, sitzung.Token, angaben);
            http.Response.Cookies.Delete(WebZweiFaktor.SchrittCookie, CookieAngaben());
        }

        internal static IResult Angemeldet(HttpContext http, (string Token, DateTimeOffset ExpiresAt) sitzung, string? zu)
        {
            SitzungSetzen(http, sitzung);
            return new SeeOther(Ziel(zu));
        }

        private static CookieOptions CookieAngaben() => new()
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Lax, // Strict ginge verloren, wenn Cloudflare Access von seiner Anmeldung zurueckleitet.
            Path = "/",
        };

        private static IResult Formular(string? zu, string? name = null, string? fehler = null, int status = StatusCodes.Status200OK)
        {
            var meldung = fehler == null ? string.Empty : $"""<p class="fehler" role="alert">{WebSeite.Text(fehler)}</p>""";

            return WebSeite.Ergebnis("Anmelden", $"""
                <p>Schritt 1 von 2. Melde dich mit deinem Quizzer-Konto an. Du bekommst es vom Spielleiter.</p>
                {meldung}
                <form class="feld-form" method="post" action="{AnmeldenPfad}">
                  <input type="hidden" name="zu" value="{WebSeite.Text(Ziel(zu))}">
                  <label for="name">Benutzername</label>
                  <input id="name" name="name" autocomplete="username" autocapitalize="none" spellcheck="false" maxlength="64" required value="{WebSeite.Text(name)}">
                  <label for="kennwort">Kennwort</label>
                  <input id="kennwort" name="kennwort" type="password" autocomplete="current-password" maxlength="256" required>
                  <button type="submit">Weiter</button>
                </form>
                """, status: status);
        }

        /// <summary>303: nach dem Formular folgt immer ein GET, auch beim Neuladen.</summary>
        private sealed class SeeOther(string pfad) : IResult
        {
            public Task ExecuteAsync(HttpContext http)
            {
                http.Response.StatusCode = StatusCodes.Status303SeeOther;
                http.Response.Headers.Location = pfad;
                return Task.CompletedTask;
            }
        }
    }
}
