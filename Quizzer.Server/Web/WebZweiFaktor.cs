using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Transfer.Server;
using Quizzer.Server.Auth;
using Quizzer.Server.Infrastructure;
using System.Security.Claims;

namespace Quizzer.Server.Web
{
    /// <summary>
    /// Der zweite Schritt der Browser-Anmeldung (M73): der Code - oder, ohne eingerichtetes TOTP, das Einrichten.
    /// Hierher kommt nur, wer gerade das Kennwort bestanden hat; das belegt der Zwischenausweis im Cookie
    /// <see cref="SchrittCookie"/>, der fuer sich keine Seite oeffnet.
    /// </summary>
    public static class WebZweiFaktor
    {
        public const string CodePfad = "/anmelden/code";

        public const string EinrichtenPfad = "/anmelden/einrichten";

        public const string SchrittCookie = "__Host-quizzer-schritt";

        internal const string CodeFalsch = "Der Code stimmt nicht oder ist schon verbraucht.";

        internal const string AdminPflicht = "Für Admin-Konten ist die Zwei-Faktor-Anmeldung Pflicht.";

        /// <summary>Was der Zwischenausweis belegt. Die Pflicht gilt jedem, der nicht ausdruecklich Mitglied ist.</summary>
        private sealed record Stand(ClaimsPrincipal Ausweis, Guid Konto, bool HatTotp, bool Pflicht);

        public static void Map(WebApplication app)
        {
            app.MapGet(CodePfad, CodeSeite).AllowAnonymous();
            Formular(app.MapPost(CodePfad, CodePruefenAsync));

            // Jeder Aufruf beginnt ein neues Geheimnis - deshalb gebremst wie die Anmeldung.
            app.MapGet(EinrichtenPfad, EinrichtenSeiteAsync).AllowAnonymous().RequireRateLimiting(ServerSetup.AuthRateLimit);
            Formular(app.MapPost(EinrichtenPfad, EinrichtenAsync));
        }

        private static void Formular(RouteHandlerBuilder route) => route
            .AllowAnonymous()
            .RequireRateLimiting(ServerSetup.AuthRateLimit)
            .WithMetadata(new RequestSizeLimitAttribute(16 * 1024))
            .AddEndpointFilter(WebAnmeldung.NurEigeneHerkunft);

        /// <summary><c>null</c> heisst: kein gueltiger Zwischenausweis, zurueck zum ersten Schritt.</summary>
        private static Stand? Schritt(HttpContext http, TokenService tokens)
            => tokens.ReadStepToken(http.Request.Cookies[SchrittCookie]) is { } ausweis
                && Guid.TryParse(ausweis.FindFirstValue(JwtRegisteredClaimNames.Sub), out var konto)
                    ? new Stand(ausweis, konto, CurrentAccount.HasTotp(ausweis), !ausweis.IsInRole(nameof(AccountRole.Member)))
                    : null;

        private static IResult CodeSeite(HttpContext http, TokenService tokens, string? zu)
            => Schritt(http, tokens) switch
            {
                null => WebAnmeldung.Weiter(WebAnmeldung.AnmeldenPfad, zu),
                { HatTotp: false } => WebAnmeldung.Weiter(EinrichtenPfad, zu),
                _ => CodeFormular(zu),
            };

        private static async Task<IResult> CodePruefenAsync(HttpContext http, WebLoginService login, TokenService tokens, CancellationToken ct)
        {
            if (!http.Request.HasFormContentType)
                return Results.BadRequest();

            var form = await http.Request.ReadFormAsync(ct);
            var zu = form["zu"].ToString();

            if (Schritt(http, tokens) is not { } schritt)
                return WebAnmeldung.Weiter(WebAnmeldung.AnmeldenPfad, zu);

            if (!schritt.HatTotp)
                return WebAnmeldung.Weiter(EinrichtenPfad, zu);

            var ausgestellt = await login.CompleteWithCodeAsync(schritt.Konto,
                schritt.Ausweis.FindFirstValue(TokenService.PasswordStateClaim), form["code"].ToString().Trim(), ct);

            return ausgestellt == null
                ? CodeFormular(zu, CodeFalsch, StatusCodes.Status401Unauthorized)
                : WebAnmeldung.Angemeldet(http, tokens.CreateWebToken(ausgestellt), zu);
        }

        private static async Task<IResult> EinrichtenSeiteAsync(HttpContext http, TokenService tokens, TwoFactorService twoFactor, string? zu, CancellationToken ct)
        {
            if (Schritt(http, tokens) is not { } schritt)
                return WebAnmeldung.Weiter(WebAnmeldung.AnmeldenPfad, zu);

            if (schritt.HatTotp)
                return WebAnmeldung.Weiter(CodePfad, zu);

            var (_, begonnen) = await twoFactor.BeginSetupAsync(schritt.Konto, mayRenew: false, ct);

            return begonnen == null
                ? WebAnmeldung.Weiter(WebAnmeldung.AnmeldenPfad, zu)
                : EinrichtenFormular(begonnen, zu, schritt.Pflicht);
        }

        private static async Task<IResult> EinrichtenAsync(HttpContext http, AccountService accounts, TwoFactorService twoFactor, TokenService tokens, CancellationToken ct)
        {
            if (!http.Request.HasFormContentType)
                return Results.BadRequest();

            var form = await http.Request.ReadFormAsync(ct);
            var zu = form["zu"].ToString();

            if (Schritt(http, tokens) is not { } schritt)
                return WebAnmeldung.Weiter(WebAnmeldung.AnmeldenPfad, zu);

            if (schritt.HatTotp)
                return WebAnmeldung.Weiter(CodePfad, zu);

            var ohne = form["ohne"].ToString().Length > 0;

            // Ueberspringen darf nur ein Mitglied; fuer Admins ist das Einrichten Pflicht (F-M36-02).
            if (ohne && !schritt.Pflicht)
                return WebAnmeldung.Angemeldet(http, tokens.CreateWebToken(schritt.Ausweis), zu);

            (string? Fehler, TotpConfirmResponse? Bestaetigt) ergebnis = ohne
                ? (AdminPflicht, null)
                : await accounts.ConfirmTotpAsync(schritt.Konto, form["code"].ToString().Trim(), mayRenew: false, ct);

            if (ergebnis.Bestaetigt is { } bestaetigt)
            {
                WebAnmeldung.SitzungSetzen(http, tokens.CreateWebToken(bestaetigt.Tokens));
                return CodesSeite(bestaetigt, zu);
            }

            // Dasselbe Geheimnis noch einmal zeigen: die App am Handy kennt es schon.
            return await twoFactor.BegunSetupAsync(schritt.Konto, ct) is { } begonnen
                ? EinrichtenFormular(begonnen, zu, schritt.Pflicht, ergebnis.Fehler,
                    ohne ? StatusCodes.Status403Forbidden : StatusCodes.Status400BadRequest)
                : WebAnmeldung.Weiter(WebAnmeldung.AnmeldenPfad, zu);
        }

        private static string Meldung(string? fehler)
            => fehler == null ? string.Empty : $"""<p class="fehler" role="alert">{WebSeite.Text(fehler)}</p>""";

        private static IResult CodeFormular(string? zu, string? fehler = null, int status = StatusCodes.Status200OK)
            => WebSeite.Ergebnis("Code eingeben", $"""
                <p>Schritt 2 von 2. Gib den Code aus deiner Authenticator-App ein.</p>
                {Meldung(fehler)}
                <form class="feld-form" method="post" action="{CodePfad}">
                  <input type="hidden" name="zu" value="{WebSeite.Text(WebAnmeldung.Ziel(zu))}">
                  <label for="code">Code <span class="zusatz">6 Ziffern, oder ein Wiederherstellungscode</span></label>
                  <input id="code" name="code" autocomplete="one-time-code" autocapitalize="none" spellcheck="false" maxlength="64" required autofocus>
                  <button type="submit">Anmelden</button>
                </form>
                <p class="zusatz"><a href="{WebAnmeldung.AnmeldenPfad}">Mit einem anderen Konto anmelden</a></p>
                """, status: status);

        private static IResult EinrichtenFormular(TotpSetupResponse begonnen, string? zu, bool pflicht, string? fehler = null, int status = StatusCodes.Status200OK)
        {
            var ziel = WebSeite.Text(WebAnmeldung.Ziel(zu));
            var warum = pflicht ? AdminPflicht : "Dann schützt neben dem Kennwort ein Code vom Handy dein Konto.";
            var schluessel = string.Join(' ', begonnen.Secret.Chunk(4).Select(gruppe => new string(gruppe)));

            var ohne = pflicht ? string.Empty : $"""
                <form method="post" action="{EinrichtenPfad}">
                  <input type="hidden" name="zu" value="{ziel}">
                  <button class="leise" type="submit" name="ohne" value="1">Jetzt nicht – ohne Zwei-Faktor weiter</button>
                </form>
                """;

            return WebSeite.Ergebnis("Zwei-Faktor einrichten", $"""
                <p>Schritt 2 von 2. Richte die Zwei-Faktor-Anmeldung ein. {WebSeite.Text(warum)}</p>
                {Meldung(fehler)}
                <ol>
                  <li>Öffne am Handy eine Authenticator-App, zum Beispiel Google Authenticator, Microsoft Authenticator
                    oder Aegis.</li>
                  <li>Scanne darin diesen QR-Code. Bist du gerade am Handy, tippe stattdessen auf
                    <a href="{WebSeite.Text(begonnen.OtpAuthUri)}">Schlüssel in die App übernehmen</a>.</li>
                </ol>
                {QrBild.Svg(begonnen.OtpAuthUri, "QR-Code für die Authenticator-App")}
                <p class="zusatz">Geht beides nicht, gib in der App diesen Schlüssel von Hand ein:
                  <code>{WebSeite.Text(schluessel)}</code></p>
                <form class="feld-form" method="post" action="{EinrichtenPfad}">
                  <input type="hidden" name="zu" value="{ziel}">
                  <label for="code">Code aus der App <span class="zusatz">6 Ziffern</span></label>
                  <input id="code" name="code" inputmode="numeric" autocomplete="one-time-code" maxlength="8" required>
                  <button type="submit">Einrichten und anmelden</button>
                </form>
                {ohne}
                """, status: status);
        }

        private static IResult CodesSeite(TotpConfirmResponse bestaetigt, string? zu)
        {
            var codes = string.Concat(bestaetigt.RecoveryCodes.Select(code => $"<li><code>{WebSeite.Text(code)}</code></li>"));

            return WebSeite.Ergebnis("Zwei-Faktor ist eingerichtet", $"""
                <p>Ab jetzt brauchst du bei jeder Anmeldung den Code aus der App – hier und im Programm.</p>
                <h2>Wiederherstellungscodes</h2>
                <p>Schreib dir diese Codes auf oder druck die Seite aus. Jeder gilt einmal und ersetzt den Code aus der
                App, wenn das Handy fehlt. <strong>Sie werden nur jetzt angezeigt.</strong></p>
                <ul class="codes">{codes}</ul>
                <p><a class="knopf" href="{WebSeite.Text(WebAnmeldung.Ziel(zu))}">Weiter</a></p>
                """, bestaetigt.Tokens.Account.UserName);
        }
    }
}
