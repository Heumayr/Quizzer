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
    /// </summary>
    public static partial class WebAnmeldung
    {
        /// <summary>Name von Schema und Richtlinie: <c>.RequireAuthorization(WebAnmeldung.Richtlinie)</c>.</summary>
        public const string Richtlinie = "web";

        public const string AnmeldenPfad = "/anmelden";

        public const string AbmeldenPfad = "/abmelden";

        /// <summary>Das Praefix verlangt vom Browser Secure, Path=/ und keine Domain.</summary>
        public const string CookieName = "__Host-quizzer";

        internal const string Fehlgeschlagen = "Benutzername, Kennwort oder Code falsch.";

        internal const string CodeNoetig = "Dieses Konto ist mit Zwei-Faktor geschützt. Bitte Kennwort und Code eingeben.";

        /// <summary>Nur schlichte Pfade auf diesem Server; <c>//fremd</c> oder <c>/\fremd</c> waeren fremde Adressen.</summary>
        [GeneratedRegex(@"^/[A-Za-z0-9_-]+(/[A-Za-z0-9_-]+)*\z")]
        private static partial Regex ZielMuster();

        public static void ConfigureServices(IServiceCollection services)
        {
            services.AddAuthentication().AddJwtBearer(Richtlinie, _ => { });

            services.AddOptions<JwtBearerOptions>(Richtlinie)
                .Configure<TokenService, AccountService>((jwt, tokens, accounts) =>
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
                            if (!await accounts.IsWebSessionActiveAsync(context.Principal!, context.HttpContext.RequestAborted))
                                context.Fail("Sitzung beendet, Konto gesperrt oder geändert.");
                        },
                        OnChallenge = context =>
                        {
                            context.HandleResponse();
                            context.Response.Redirect($"{AnmeldenPfad}?zu={Uri.EscapeDataString(context.Request.Path)}");
                            return Task.CompletedTask;
                        },
                    };
                });

            // Ohne TOTP-Pflicht: ein neuer Admin richtet TOTP erst im WPF ein und muss es dafuer laden koennen.
            services.AddAuthorizationBuilder()
                .AddPolicy(Richtlinie, p => p.AddAuthenticationSchemes(Richtlinie).RequireAuthenticatedUser());
        }

        public static void Map(WebApplication app)
        {
            app.MapGet(AnmeldenPfad, (string? zu) => Formular(zu)).AllowAnonymous();

            app.MapPost(AnmeldenPfad, AnmeldenAsync)
                .AllowAnonymous()
                .RequireRateLimiting(ServerSetup.AuthRateLimit)
                .WithMetadata(new RequestSizeLimitAttribute(16 * 1024))
                .AddEndpointFilter(NurEigeneHerkunft);

            app.MapPost(AbmeldenPfad, async (HttpContext http, AccountService accounts, CancellationToken ct) =>
            {
                await accounts.EndWebSessionAsync(http.User, ct);
                http.Response.Cookies.Delete(CookieName, CookieAngaben());
                return Weiter(AnmeldenPfad);
            })
                .RequireAuthorization(Richtlinie)
                .AddEndpointFilter(NurEigeneHerkunft);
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

        private static async Task<IResult> AnmeldenAsync(HttpContext http, AccountService accounts, TokenService tokens, CancellationToken ct)
        {
            if (!http.Request.HasFormContentType)
                return Results.BadRequest();

            var form = await http.Request.ReadFormAsync(ct);
            var (name, ziel) = (form["name"].ToString(), form["zu"].ToString());

            var ergebnis = await accounts.LoginAsync(name, form["kennwort"].ToString(), form["code"].ToString().Trim(), ct);
            if (ergebnis.Tokens is not { } ausgestellt)
                return Formular(ziel, name, ergebnis.TotpRequired ? CodeNoetig : Fehlgeschlagen, StatusCodes.Status401Unauthorized);

            // Der Erneuerungsschluessel selbst bleibt am Server: im Cookie steht nur sein Hash als Sitzungskennung.
            var (ausweis, ablauf) = tokens.CreateWebToken(ausgestellt);
            var angaben = CookieAngaben();
            angaben.Expires = ablauf;
            http.Response.Cookies.Append(CookieName, ausweis, angaben);

            return Weiter(Ziel(ziel));
        }

        internal static string Ziel(string? zu) => zu != null && ZielMuster().IsMatch(zu) ? zu : DownloadSeite.Pfad;

        /// <summary>303: nach dem Formular folgt immer ein GET, auch beim Neuladen.</summary>
        private static IResult Weiter(string pfad) => new SeeOther(pfad);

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
                <p>Melde dich mit deinem Quizzer-Konto an. Du bekommst es vom Spielleiter.</p>
                {meldung}
                <form class="feld-form" method="post" action="{AnmeldenPfad}">
                  <input type="hidden" name="zu" value="{WebSeite.Text(Ziel(zu))}">
                  <label for="name">Benutzername</label>
                  <input id="name" name="name" autocomplete="username" autocapitalize="none" spellcheck="false" maxlength="64" required value="{WebSeite.Text(name)}">
                  <label for="kennwort">Kennwort</label>
                  <input id="kennwort" name="kennwort" type="password" autocomplete="current-password" maxlength="256" required>
                  <label for="code">Code <span class="zusatz">nur mit Zwei-Faktor-Anmeldung</span></label>
                  <input id="code" name="code" autocomplete="one-time-code" autocapitalize="none" spellcheck="false" maxlength="64">
                  <button type="submit">Anmelden</button>
                </form>
                """, status: status);
        }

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
