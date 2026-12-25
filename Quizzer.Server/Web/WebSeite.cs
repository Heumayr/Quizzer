using System.Net;

namespace Quizzer.Server.Web
{
    /// <summary>
    /// Der gemeinsame Rahmen aller Browserseiten des Servers (M52): Kopf, Stil, Fusszeile und die eigene CSP.
    /// Ohne JavaScript - die CSP erlaubt nur die eigene CSS-Datei und Formulare an diesen Server.
    /// </summary>
    public static class WebSeite
    {
        public const string StilPfad = "/web/quizzer.css";

        /// <summary>Caddy setzt seine strengere Vorgabe nur, wo die Antwort keine eigene CSP traegt (deploy/Caddyfile).</summary>
        public const string Csp = "default-src 'none'; style-src 'self'; form-action 'self'; base-uri 'none'; frame-ancestors 'none'";

        /// <summary>Text sicher in HTML einsetzen - jeder Wert, der nicht als Konstante im Quelltext steht, geht hier durch.</summary>
        public static string Text(string? wert) => WebUtility.HtmlEncode(wert ?? string.Empty);

        /// <param name="titel">Klartext, wird hier maskiert.</param>
        /// <param name="rumpfHtml">Fertiges HTML; fremde Werte darin vorher durch <see cref="Text"/>.</param>
        /// <param name="angemeldetAls">Name fuer die Kopfzeile samt Abmelden-Knopf; <c>null</c> ohne Anmeldung.</param>
        public static IResult Ergebnis(string titel, string rumpfHtml, string? angemeldetAls = null, int status = StatusCodes.Status200OK)
            => new Seite(Rahmen(titel, rumpfHtml, angemeldetAls), status);

        private static string Rahmen(string titel, string rumpfHtml, string? angemeldetAls)
        {
            var konto = angemeldetAls == null
                ? string.Empty
                : $"""
                  <form class="konto" method="post" action="{WebAnmeldung.AbmeldenPfad}">
                    <span>{Text(angemeldetAls)}</span>
                    <button class="leise" type="submit">Abmelden</button>
                  </form>
                  """;

            return $"""
                <!DOCTYPE html>
                <html lang="de">
                <head>
                  <meta charset="utf-8">
                  <meta name="viewport" content="width=device-width, initial-scale=1">
                  <meta name="robots" content="noindex">
                  <title>{Text(titel)} · Quizzer</title>
                  <link rel="stylesheet" href="{StilPfad}">
                </head>
                <body>
                  <header>
                    <span class="marke">Quizzer</span>
                    {konto}
                  </header>
                  <main>
                    <h1>{Text(titel)}</h1>
                    {rumpfHtml}
                  </main>
                </body>
                </html>
                """;
        }

        private sealed class Seite(string html, int status) : IResult
        {
            public Task ExecuteAsync(HttpContext http)
            {
                http.Response.Headers.ContentSecurityPolicy = Csp;
                http.Response.Headers.CacheControl = "no-store";
                return Results.Content(html, "text/html; charset=utf-8", statusCode: status).ExecuteAsync(http);
            }
        }
    }
}
