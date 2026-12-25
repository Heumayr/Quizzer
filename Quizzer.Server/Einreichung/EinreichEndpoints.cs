using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Transfer.Einreichung;
using Quizzer.DataModels.Transfer.Server;
using Quizzer.Logic.Context;
using Quizzer.Server.Auth;
using Quizzer.Server.Infrastructure;

namespace Quizzer.Server.Einreichung
{
    /// <summary>
    /// Fragen von Freunden (M51, Nr. 14). Die Seite unter <c>/einreichen/{code}</c> ist anonym und kann nur eines:
    /// eine Einreichung ablegen. Lesen, freigeben und löschen geht nur angemeldet, und nur bei eigenen Links.
    /// </summary>
    public static class EinreichEndpoints
    {
        /// <summary>
        /// Begrenzt den Körper, bevor er gelesen wird. Größer als ein erlaubtes Bild: bei einem etwas zu großen soll
        /// die Seite mit allen Texten zurückkommen, dafür muss sie den Körper gelesen haben.
        /// </summary>
        internal const long MaxKoerper = 30L * 1024 * 1024;

        public static void MapApi(RouteGroupBuilder api)
        {
            var gruppe = api.MapGroup("/einreichungen");

            gruppe.MapGet("", async (HttpContext http, EinreichungSpeicher speicher, CancellationToken ct) =>
                Results.Ok(await speicher.UebersichtAsync(Konto(http), ct)));

            gruppe.MapPost("/links", async (NeuerEinreichLink neu, HttpContext http, EinreichungSpeicher speicher, CancellationToken ct) =>
            {
                var (fehler, link) = await speicher.NeuerLinkAsync(Konto(http), neu, ct);
                return fehler != null ? Results.BadRequest(new ApiError(fehler)) : Results.Ok(link);
            });

            gruppe.MapDelete("/links/{id:guid}", async (Guid id, HttpContext http, EinreichungSpeicher speicher, CancellationToken ct) =>
                await speicher.BeendeLinkAsync(Konto(http), id, ct) ? Results.NoContent() : Results.NotFound());

            gruppe.MapGet("/{id:guid}/bild", async (Guid id, HttpContext http, EinreichungSpeicher speicher, CancellationToken ct) =>
                await speicher.BildAsync(Konto(http), id, ct) is { } bild ? Results.File(bild.Inhalt, bild.Typ) : Results.NotFound());

            gruppe.MapDelete("/{id:guid}", async (Guid id, HttpContext http, EinreichungSpeicher speicher, CancellationToken ct) =>
                await speicher.LoescheAsync(Konto(http), id, ct) ? Results.NoContent() : Results.NotFound());
        }

        public static void MapSeiten(WebApplication app)
        {
            var seiten = app.MapGroup(EinreichGrenzen.Seitenpfad).AllowAnonymous().RequireRateLimiting(ServerSetup.EinreichRateLimit);

            seiten.MapGet("/{code}", async (string code, string? art, EinreichungSpeicher speicher, CancellationToken ct) =>
                await GueltigAsync(speicher, code, ct) is { } link
                    ? EinreichSeite.Formular(code, link.Name, EinreichFormular.Leer(EinreichFormular.ArtZu(art)), [])
                    : EinreichSeite.LinkUngueltig());

            seiten.MapGet("/{code}/danke", async (string code, string? art, EinreichungSpeicher speicher, CancellationToken ct) =>
                await GueltigAsync(speicher, code, ct) is { } link
                    ? EinreichSeite.Danke(code, link.Name, art ?? string.Empty)
                    : EinreichSeite.LinkUngueltig());

            // Ohne den Filter NurEigeneHerkunft: hier gibt es keine Anmeldung, die eine fremde Seite ausnutzen könnte,
            // und ältere iPhones nennen beim Absenden keine Herkunft - sie kämen nie durch.
            seiten.MapPost("/{code}", EinreichenAsync);
        }

        private static async Task<IResult> EinreichenAsync(string code, HttpContext http, EinreichungSpeicher speicher, CancellationToken ct)
        {
            // Erst der Link, dann der Körper: wer keinen gültigen hat, schickt gar kein Bild herein.
            if (await GueltigAsync(speicher, code, ct) is not { } link)
                return EinreichSeite.LinkUngueltig();

            if (await LiesFormularAsync(http, ct) is not { } felder)
                return EinreichSeite.Formular(code, link.Name, EinreichFormular.Leer(EinreichFormular.ArtZu(null)), [ZuGross], StatusCodes.Status413PayloadTooLarge);

            var formular = EinreichFormular.Lies(felder);
            var fehler = new List<string>();
            var (bild, bildTyp) = formular.NimmtBild ? await LiesBildAsync(felder.Files.GetFile("bild"), fehler, ct) : (null, null);
            var entwurf = formular.Pruefe(bild != null, fehler);

            // Das letzte Netz: was hier keine Frage ergibt, könnte auch der Spielleiter nicht freigeben.
            if (entwurf != null && KiEntwurfUebersetzer.Baue(entwurf, Guid.Empty, _ => "bild.png", DateTime.Today) is { Frage: null } gescheitert)
                fehler.AddRange(gescheitert.Hinweise);

            if (entwurf == null || fehler.Count > 0)
                return EinreichSeite.Formular(code, link.Name, formular, fehler, StatusCodes.Status400BadRequest);

            var einreichung = new EinreichungDto { Von = formular.Name, Entwurf = entwurf, BildTyp = bildTyp };

            return await speicher.LegeAbAsync(code, einreichung, bild, ct) switch
            {
                // Umleiten statt antworten: Neuladen der Dankeseite schickt nichts noch einmal ab.
                EinreichungSpeicher.Ablage.Angenommen => new Weiterleitung($"{EinreichGrenzen.Seitenpfad}/{link.Code}/danke?art={formular.Frageart.Schluessel}"),
                EinreichungSpeicher.Ablage.Voll => EinreichSeite.Formular(code, link.Name, formular,
                    ["Gerade warten zu viele Fragen auf die Durchsicht. Bitte später noch einmal versuchen."], StatusCodes.Status503ServiceUnavailable),
                _ => EinreichSeite.LinkUngueltig(),
            };
        }

        private static readonly string ZuGross = $"Das war zu groß oder nicht lesbar. Ein Bild darf höchstens {EinreichGrenzen.MaxBildBytes / 1024 / 1024} MB haben.";

        private static async Task<IFormCollection?> LiesFormularAsync(HttpContext http, CancellationToken ct)
        {
            if (!http.Request.HasFormContentType || http.Request.ContentLength > MaxKoerper)
                return null;

            // Ohne Längenangabe (chunked) greift diese Grenze beim Lesen.
            if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } grenze)
                grenze.MaxRequestBodySize = MaxKoerper;

            try
            {
                return await http.Request.ReadFormAsync(new FormOptions { MultipartBodyLengthLimit = MaxKoerper, ValueCountLimit = 64, ValueLengthLimit = 16 * 1024 }, ct);
            }
            catch (Exception e) when (e is InvalidDataException or BadHttpRequestException)
            {
                return null;
            }
        }

        private static async Task<(byte[]? Bild, string? Typ)> LiesBildAsync(IFormFile? datei, List<string> fehler, CancellationToken ct)
        {
            if (datei is not { Length: > 0 })
                return (null, null);

            if (datei.Length > EinreichGrenzen.MaxBildBytes)
            {
                fehler.Add(ZuGross);
                return (null, null);
            }

            using var puffer = new MemoryStream();
            await datei.CopyToAsync(puffer, ct);
            var bild = puffer.ToArray();

            if (Bildtyp.Erkenne(bild) is { } typ)
                return (bild, typ);

            fehler.Add("Diese Datei ist kein Bild im Format JPEG, PNG oder WebP.");
            return (null, null);
        }

        /// <summary>Ein gesperrtes Konto nimmt auch keine Einreichungen mehr an.</summary>
        private static async Task<EinreichungSpeicher.Link?> GueltigAsync(EinreichungSpeicher speicher, string code, CancellationToken ct)
        {
            if (await speicher.FindeAsync(code, ct) is not { } link)
                return null;

            await using var context = new DataContext();
            return await context.Accounts.AsNoTracking().AnyAsync(a => a.Id == link.Konto && !a.IsDisabled, ct) ? link : null;
        }

        private static Guid Konto(HttpContext http) => CurrentAccount.From(http.User).AccountId;

        /// <summary>303 - der Browser holt das Ziel mit GET.</summary>
        private sealed class Weiterleitung(string ziel) : IResult
        {
            public Task ExecuteAsync(HttpContext http)
            {
                http.Response.StatusCode = StatusCodes.Status303SeeOther;
                http.Response.Headers.Location = ziel;
                return Task.CompletedTask;
            }
        }
    }
}
