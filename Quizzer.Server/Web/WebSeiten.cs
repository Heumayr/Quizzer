namespace Quizzer.Server.Web
{
    /// <summary>
    /// Die Browserseiten des Servers (M52), alle ausserhalb von <c>/api/v1</c> und damit am Versionsriegel vorbei.
    /// Eine neue Seite bekommt hier ihre Zeile, ihren Rahmen aus <see cref="WebSeite"/> und entweder
    /// <see cref="WebAnmeldung.Richtlinie"/> oder einen Eintrag in <see cref="Endpoints.AnonymousRoutes"/>.
    /// </summary>
    public static class WebSeiten
    {
        private const string StilDatei = "quizzer.css";

        public static void Map(WebApplication app)
        {
            app.MapGet("/", () => Results.Redirect(DownloadSeite.Pfad)).AllowAnonymous();

            app.MapGet(WebSeite.StilPfad, () => Results.Stream(
                    typeof(WebSeiten).Assembly.GetManifestResourceStream(StilDatei)!, "text/css; charset=utf-8"))
                .AllowAnonymous();

            WebAnmeldung.Map(app);
            DownloadSeite.Map(app);
            Einreichung.EinreichEndpoints.MapSeiten(app);
        }

        /// <summary>Die Bremse antwortet sonst mit einer leeren Seite; unter <c>/api/v1</c> bleibt es dabei.</summary>
        public static async ValueTask ZuVieleAnfragenAsync(HttpContext http)
        {
            if (!http.Request.Path.StartsWithSegments("/api"))
                await WebSeite.Ergebnis("Zu viele Versuche", "<p>Bitte warte eine Minute und versuch es dann noch einmal.</p>",
                    status: StatusCodes.Status429TooManyRequests).ExecuteAsync(http);
        }
    }
}
