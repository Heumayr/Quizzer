using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Transfer.Einreichung;
using Quizzer.DataModels.Transfer.Server;
using Quizzer.Server.Einreichung;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Quizzer.Server.Tests
{
    /// <summary>
    /// Fragen von Freunden (M51, Nr. 14). Die Einreichseite ist der einzige Ort, an dem jemand ohne Konto etwas
    /// ablegt - geprüft wird deshalb vor allem, was sie <b>nicht</b> zulässt.
    /// </summary>
    [TestClass]
    public sealed class EinreichungTests
    {
        private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];

        private static WebApplicationFactory<Program> Server(TimeProvider? uhr = null, int jeMinute = 1000) => ServerTestHost.CreateFactory(
            extra: new Dictionary<string, string?>
            {
                ["Quizzer:MediaRoot"] = Path.Combine(ServerTestHost.MediaRoot, "einreichung-" + Guid.NewGuid().ToString("N")),
                ["Quizzer:EinreichRequestsPerMinute"] = jeMinute.ToString(),
            },
            services: s =>
            {
                if (uhr != null)
                    s.AddSingleton(uhr);
            });

        /// <summary>Ein Browser: folgt keiner Umleitung und nennt kein Abgleichformat.</summary>
        private static HttpClient Browser(WebApplicationFactory<Program> factory)
        {
            var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
            client.DefaultRequestHeaders.Remove(ApiInfo.SyncFormatHeader);
            return client;
        }

        private static async Task<EinreichLinkDto> LinkAsync(HttpClient konto, string name = "Silvesterquiz", int tage = 30)
        {
            var antwort = await konto.PostAsJsonAsync("/api/v1/einreichungen/links", new NeuerEinreichLink(name, tage));
            Assert.AreEqual(HttpStatusCode.OK, antwort.StatusCode, await antwort.Content.ReadAsStringAsync());
            return (await antwort.Content.ReadFromJsonAsync<EinreichLinkDto>())!;
        }

        private static async Task<EinreichungenUebersicht> StandAsync(HttpClient konto)
            => (await konto.GetFromJsonAsync<EinreichungenUebersicht>("/api/v1/einreichungen"))!;

        private static MultipartFormDataContent Formular(string art, byte[]? bild, params (string Name, string Wert)[] felder)
        {
            var form = new MultipartFormDataContent { { new StringContent(art), "art" } };

            foreach (var (name, wert) in felder)
                form.Add(new StringContent(wert), name);

            if (bild != null)
            {
                var teil = new ByteArrayContent(bild);
                teil.Headers.ContentType = new MediaTypeHeaderValue("image/png");
                form.Add(teil, "bild", "foto.png");
            }

            return form;
        }

        private static MultipartFormDataContent Einfache(string frage = "Wie heißt der höchste Berg Österreichs?", byte[]? bild = null)
            => Formular("frage", bild, ("name", "Mia"), ("frage", frage), ("antwort", "Großglockner"), ("schwierigkeit", "2"), ("thema", "Berge"));

        [TestMethod]
        public async Task AFriendSubmitsAndOnlyTheOwnerSeesIt()
        {
            await using var factory = Server();
            var (konto, _) = await ServerTestHost.NewMemberAsync(factory, "leiter");
            var (fremd, _) = await ServerTestHost.NewMemberAsync(factory, "fremd");
            var link = await LinkAsync(konto);
            var browser = Browser(factory);

            var seite = await browser.GetAsync("/einreichen/" + link.Code);
            Assert.AreEqual(HttpStatusCode.OK, seite.StatusCode);
            Assert.AreEqual("text/html", seite.Content.Headers.ContentType!.MediaType);

            var gesendet = await browser.PostAsync("/einreichen/" + link.Code, Einfache(bild: Png));
            Assert.AreEqual(HttpStatusCode.SeeOther, gesendet.StatusCode, await gesendet.Content.ReadAsStringAsync());
            Assert.AreEqual(HttpStatusCode.OK, (await browser.GetAsync(gesendet.Headers.Location)).StatusCode);

            var einreichung = (await StandAsync(konto)).Einreichungen.Single();
            Assert.AreEqual("Mia", einreichung.Von);
            Assert.AreEqual(QuestionType.Default, einreichung.Entwurf.Typ);
            Assert.AreEqual("Großglockner", einreichung.Entwurf.Aufloesung);
            Assert.AreEqual("image/png", einreichung.BildTyp);
            CollectionAssert.AreEqual(Png, await konto.GetByteArrayAsync($"/api/v1/einreichungen/{einreichung.Id}/bild"));

            // Das andere Konto sieht nichts, holt kein Bild, löscht nichts und beendet den Link nicht.
            var leer = await StandAsync(fremd);
            Assert.AreEqual(0, leer.Einreichungen.Count + leer.Links.Count);
            Assert.AreEqual(HttpStatusCode.NotFound, (await fremd.GetAsync($"/api/v1/einreichungen/{einreichung.Id}/bild")).StatusCode);
            Assert.AreEqual(HttpStatusCode.NotFound, (await fremd.DeleteAsync($"/api/v1/einreichungen/{einreichung.Id}")).StatusCode);
            Assert.AreEqual(HttpStatusCode.NotFound, (await fremd.DeleteAsync($"/api/v1/einreichungen/links/{link.Id}")).StatusCode);
            Assert.AreEqual(1, (await StandAsync(konto)).Einreichungen.Count);

            Assert.AreEqual(HttpStatusCode.NoContent, (await konto.DeleteAsync($"/api/v1/einreichungen/{einreichung.Id}")).StatusCode);
            Assert.AreEqual(0, (await StandAsync(konto)).Einreichungen.Count);
        }

        [TestMethod]
        public async Task WithoutAnAccountNothingCanBeReadOrManaged()
        {
            await using var factory = Server();
            var anonym = factory.CreateClient();
            var id = Guid.NewGuid();

            Assert.AreEqual(HttpStatusCode.Unauthorized, (await anonym.GetAsync("/api/v1/einreichungen")).StatusCode);
            Assert.AreEqual(HttpStatusCode.Unauthorized, (await anonym.PostAsJsonAsync("/api/v1/einreichungen/links", new NeuerEinreichLink("x", 1))).StatusCode);
            Assert.AreEqual(HttpStatusCode.Unauthorized, (await anonym.GetAsync($"/api/v1/einreichungen/{id}/bild")).StatusCode);
            Assert.AreEqual(HttpStatusCode.Unauthorized, (await anonym.DeleteAsync($"/api/v1/einreichungen/{id}")).StatusCode);
        }

        [TestMethod]
        public async Task ExpiredEndedAndUnknownLinksLookTheSame()
        {
            var uhr = new ManualTimeProvider(DateTimeOffset.UtcNow);
            await using var factory = Server(uhr);
            var (konto, _) = await ServerTestHost.NewMemberAsync(factory, "leiter");
            var beendet = await LinkAsync(konto, "Beendet");
            var abgelaufen = await LinkAsync(konto, "Abgelaufen", tage: 1);
            var browser = Browser(factory);

            Assert.AreEqual(HttpStatusCode.NoContent, (await konto.DeleteAsync($"/api/v1/einreichungen/links/{beendet.Id}")).StatusCode);
            Assert.AreEqual(HttpStatusCode.OK, (await browser.GetAsync("/einreichen/" + abgelaufen.Code)).StatusCode);
            uhr.Advance(TimeSpan.FromDays(1));

            var seiten = new HashSet<string>();
            foreach (var code in new[] { beendet.Code, abgelaufen.Code, new string('0', 32) })
            {
                var antwort = await browser.GetAsync("/einreichen/" + code);
                Assert.AreEqual(HttpStatusCode.NotFound, antwort.StatusCode);
                seiten.Add(await antwort.Content.ReadAsStringAsync());
                Assert.AreEqual(HttpStatusCode.NotFound, (await browser.PostAsync("/einreichen/" + code, Einfache())).StatusCode);
            }

            Assert.AreEqual(1, seiten.Count, "Die Antwort verrät, ob es den Link einmal gab.");
        }

        [TestMethod]
        public async Task ADisabledAccountTakesNoSubmissions()
        {
            await using var factory = Server();
            var (konto, ausweis) = await ServerTestHost.NewMemberAsync(factory, "leiter");
            var link = await LinkAsync(konto);
            var admin = ServerTestHost.Authorized(factory, await ServerTestHost.LoginAsync(factory.CreateClient(), ServerTestHost.AdminUser, ServerTestHost.AdminPassword));

            var sperre = await admin.PutAsJsonAsync($"/api/v1/accounts/{ausweis.Account.AccountId}", new UpdateAccountRequest(null, null, true));
            Assert.AreEqual(HttpStatusCode.NoContent, sperre.StatusCode, await sperre.Content.ReadAsStringAsync());
            Assert.AreEqual(HttpStatusCode.NotFound, (await Browser(factory).PostAsync("/einreichen/" + link.Code, Einfache())).StatusCode);
        }

        [TestMethod]
        public async Task WhatFriendsTypeNeverBecomesMarkup()
        {
            const string boese = "\"><script>alert(1)</script>";
            await using var factory = Server();
            var (konto, _) = await ServerTestHost.NewMemberAsync(factory, "leiter");
            var link = await LinkAsync(konto, "<b>Fest</b>");

            // Ohne Antwort: die Seite kommt mit allen Eingaben zurück.
            var antwort = await Browser(factory).PostAsync("/einreichen/" + link.Code,
                Formular("frage", null, ("name", boese), ("frage", boese), ("thema", boese), ("quelle", boese), ("zeile1", boese)));
            var html = await antwort.Content.ReadAsStringAsync();

            Assert.AreEqual(HttpStatusCode.BadRequest, antwort.StatusCode);
            StringAssert.Contains(html, "&lt;script&gt;", "Die Eingaben kamen nicht zurück - dann prüft der Test nichts.");
            Assert.IsFalse(html.Contains("<script", StringComparison.OrdinalIgnoreCase));
            Assert.IsFalse(html.Contains("<b>Fest"));
        }

        [TestMethod]
        public async Task AFileThatIsNoImageAndOneThatIsTooBigAreRefused()
        {
            await using var factory = Server();
            var (konto, _) = await ServerTestHost.NewMemberAsync(factory, "leiter");
            var pfad = "/einreichen/" + (await LinkAsync(konto)).Code;
            var browser = Browser(factory);
            var knappZuGross = new byte[EinreichGrenzen.MaxBildBytes + 1];
            Png.CopyTo(knappZuGross, 0);

            Assert.AreEqual(HttpStatusCode.BadRequest, (await browser.PostAsync(pfad, Einfache(bild: "<svg onload=alert(1)>"u8.ToArray()))).StatusCode);
            var zuGross = await browser.PostAsync(pfad, Einfache(bild: knappZuGross));
            Assert.AreEqual(HttpStatusCode.BadRequest, zuGross.StatusCode);
            StringAssert.Contains(await zuGross.Content.ReadAsStringAsync(), "glockner", "Die Texte gingen verloren.");
            Assert.AreEqual(HttpStatusCode.RequestEntityTooLarge, (await browser.PostAsync(pfad, Einfache(bild: new byte[EinreichEndpoints.MaxKoerper + 1]))).StatusCode);
            Assert.AreEqual(0, (await StandAsync(konto)).Einreichungen.Count);
        }

        [TestMethod]
        public async Task SendingTheSameFormTwiceGivesOneSubmission()
        {
            await using var factory = Server();
            var (konto, _) = await ServerTestHost.NewMemberAsync(factory, "leiter");
            var pfad = "/einreichen/" + (await LinkAsync(konto)).Code;
            var browser = Browser(factory);

            Assert.AreEqual(HttpStatusCode.SeeOther, (await browser.PostAsync(pfad, Einfache())).StatusCode);
            Assert.AreEqual(HttpStatusCode.SeeOther, (await browser.PostAsync(pfad, Einfache())).StatusCode);
            Assert.AreEqual(1, (await StandAsync(konto)).Einreichungen.Count);

            Assert.AreEqual(HttpStatusCode.SeeOther, (await browser.PostAsync(pfad, Einfache("Eine andere Frage?"))).StatusCode);
            Assert.AreEqual(2, (await StandAsync(konto)).Einreichungen.Count);
        }

        [TestMethod]
        public async Task ALinkHoldsOnlySoManyWaitingSubmissions()
        {
            await using var factory = Server();
            var (konto, _) = await ServerTestHost.NewMemberAsync(factory, "leiter");
            var pfad = "/einreichen/" + (await LinkAsync(konto)).Code;
            var browser = Browser(factory);

            for (var i = 0; i < EinreichGrenzen.MaxOffenJeLink; i++)
                Assert.AreEqual(HttpStatusCode.SeeOther, (await browser.PostAsync(pfad, Einfache($"Frage {i}?"))).StatusCode);

            Assert.AreEqual(HttpStatusCode.ServiceUnavailable, (await browser.PostAsync(pfad, Einfache("Eine zu viel?"))).StatusCode);

            var stand = await StandAsync(konto);
            Assert.AreEqual(EinreichGrenzen.MaxOffenJeLink, stand.Einreichungen.Count);
            await konto.DeleteAsync($"/api/v1/einreichungen/{stand.Einreichungen[0].Id}");
            Assert.AreEqual(HttpStatusCode.SeeOther, (await browser.PostAsync(pfad, Einfache("Wieder Platz?"))).StatusCode);
        }

        [TestMethod]
        public async Task TooManyRequestsFromOneAddressAreSlowedDown()
        {
            await using var factory = Server(jeMinute: 3);
            var browser = Browser(factory);

            for (var i = 0; i < 3; i++)
                Assert.AreEqual(HttpStatusCode.NotFound, (await browser.GetAsync("/einreichen/geraten" + i)).StatusCode);

            Assert.AreEqual(HttpStatusCode.TooManyRequests, (await browser.GetAsync("/einreichen/geraten")).StatusCode);
        }

        [TestMethod]
        public async Task LinksNeedANameAndSaneLifetimeAndAreLimited()
        {
            await using var factory = Server();
            var (konto, _) = await ServerTestHost.NewMemberAsync(factory, "leiter");

            foreach (var falsch in new[] { new NeuerEinreichLink(" ", 30), new NeuerEinreichLink("x", 0), new NeuerEinreichLink("x", EinreichGrenzen.MaxGueltigTage + 1) })
                Assert.AreEqual(HttpStatusCode.BadRequest, (await konto.PostAsJsonAsync("/api/v1/einreichungen/links", falsch)).StatusCode, falsch.ToString());

            for (var i = 0; i < EinreichGrenzen.MaxLinksJeKonto; i++)
                await LinkAsync(konto, "Link " + i);

            Assert.AreEqual(HttpStatusCode.BadRequest, (await konto.PostAsJsonAsync("/api/v1/einreichungen/links", new NeuerEinreichLink("zu viel", 30))).StatusCode);
            Assert.AreEqual(EinreichGrenzen.MaxLinksJeKonto, (await StandAsync(konto)).Links.Select(l => l.Code).Distinct().Count());
        }
    }
}
