using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LocalBuzzer.Service.Base.States
{
    /// <summary>
    /// Das Bild der laufenden Frage für die Telefone (M54, „Wo ist das?"). Es geht als Bytes hinaus und unter einer
    /// Zufallskennung: Dateiname („paris.png") und Aufnahmedaten verrieten sonst die Lösung.
    /// </summary>
    public sealed record Fragebild(Guid Kennung, byte[] Png)
    {
        public string Adresse => $"/fragebild/{Kennung:N}";

        /// <param name="laufendes">Das Bild der laufenden Frage - eine alte Adresse führt ins Leere.</param>
        public static void Map(IEndpointRouteBuilder app, Func<Fragebild?> laufendes)
            => app.MapGet("/fragebild/{kennung:guid}", (Guid kennung, HttpContext http) =>
            {
                if (laufendes() is not { } bild || bild.Kennung != kennung)
                    return Results.NotFound();

                // Dieselbe Kennung ist immer dasselbe Bild - nach dem Wiederverbinden nicht noch einmal laden.
                http.Response.Headers.CacheControl = "private, max-age=3600, immutable";
                return Results.Bytes(bild.Png, "image/png");
            });
    }
}
