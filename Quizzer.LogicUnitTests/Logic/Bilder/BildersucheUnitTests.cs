using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Logic.Bilder;
using Quizzer.Logic.Ki;
using System.Net;
using System.Net.Http.Headers;

namespace Quizzer.LogicUnitTests.Logic.Bilder
{
    /// <summary>M77: die Bildersuche gegen nachgestellte Antworten im Format der MediaWiki-API (formatversion=2).</summary>
    [TestClass]
    public sealed class BildersucheUnitTests
    {
        private sealed class Netz(Func<Uri, HttpResponseMessage> antwort) : HttpMessageHandler
        {
            public List<string> Fragen { get; } = [];

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            {
                Fragen.Add(Uri.UnescapeDataString(request.RequestUri!.AbsoluteUri));
                return Task.FromResult(antwort(request.RequestUri));
            }
        }

        private static HttpResponseMessage Json(string text) => new(HttpStatusCode.OK) { Content = new StringContent(text, System.Text.Encoding.UTF8, "application/json") };

        private static HttpResponseMessage Bild(string typ = "image/jpeg")
        {
            var inhalt = new ByteArrayContent([1, 2, 3]);
            inhalt.Headers.ContentType = new MediaTypeHeaderValue(typ);
            return new(HttpStatusCode.OK) { Content = inhalt };
        }

        private static string Datei(string titel, int index = 1, string mime = "image/jpeg", int breite = 3000, string thumb = "https://upload.wikimedia.org/klein.jpg", string? nichtFrei = null)
            => $$$"""
               {"title":"{{{titel}}}","index":{{{index}}},"imageinfo":[{"thumburl":"{{{thumb}}}","width":{{{breite}}},"mime":"{{{mime}}}",
                "descriptionurl":"https://commons.wikimedia.org/wiki/x","extmetadata":{"Artist":{"value":"<a href=\"x\">Anna &amp; Bert</a>"},"LicenseShortName":{"value":"CC BY-SA 4.0"}{{{(nichtFrei == null ? "" : ",\"NonFree\":{\"value\":" + nichtFrei + "}")}}} } }]}
               """;

        private static string Seiten(params string[] seiten) => $$$"""{"query":{"pages":[{{{string.Join(',', seiten)}}}]} }""";

        private static HttpResponseMessage Wikimedia(Uri adresse)
        {
            var frage = Uri.UnescapeDataString(adresse.AbsoluteUri);

            if (adresse.Host == "upload.wikimedia.org")
                return Bild();

            if (frage.Contains("pageimages"))
                return Json(Seiten("""{"title":"Paris","index":2,"pageimage":"Paris.jpg"}""", """{"title":"Eiffelturm","index":1,"pageimage":"Tour_Eiffel.jpg"}""", """{"title":"Liste","index":3}"""));

            return adresse.Host is "de.wikipedia.org" or "en.wikipedia.org"
                ? Json(Seiten(Datei("Datei:Paris.jpg"), Datei("Datei:Tour Eiffel.jpg")))
                : Json(Seiten(Datei("File:Nacht.jpg", 3), Datei("File:Tour Eiffel.jpg", 1), Datei("File:Plan.pdf", 2, "application/pdf"), Datei("File:Mini.png", 4, "image/png", 120)));
        }

        [TestMethod]
        public async Task ArticlePicturesComeFirstInSearchOrderAndNothingTwice()
        {
            var netz = new Netz(Wikimedia);
            using var suche = new Bildersuche(netz);

            var treffer = await suche.SucheAsync("Eiffelturm | Eiffel Tower", CancellationToken.None);

            CollectionAssert.AreEqual(new[] { "Tour Eiffel", "Paris", "Nacht" }, treffer.Select(t => t.Titel).ToArray());
            Assert.AreEqual("Anna & Bert", treffer[0].Urheber);
            StringAssert.Contains(treffer[0].Nachweis, "CC BY-SA 4.0");

            // Deutsch fragt den deutschen Artikel, Englisch das englisch beschriftete Commons.
            Assert.IsTrue(netz.Fragen.Any(f => f.Contains("de.wikipedia.org") && f.EndsWith("gsrsearch=Eiffelturm")), string.Join("\n", netz.Fragen));
            Assert.IsTrue(netz.Fragen.Any(f => f.Contains("commons.wikimedia.org") && f.Contains("Eiffel Tower")), string.Join("\n", netz.Fragen));
        }

        private static HttpResponseMessage Film(Uri adresse, string? nichtFrei)
        {
            var frage = Uri.UnescapeDataString(adresse.AbsoluteUri);
            var englisch = adresse.Host == "en.wikipedia.org";

            if (frage.Contains("pageimages"))
                return Json(Seiten(englisch ? """{"index":1,"pageimage":"Godfather_ver1.jpg"}""" : """{"index":1,"pageimage":"Marlon.jpg"}"""));

            return adresse.Host switch
            {
                "en.wikipedia.org" => Json(Seiten(Datei("File:Godfather ver1.jpg", breite: 250, nichtFrei: nichtFrei))),
                "de.wikipedia.org" => Json(Seiten(Datei("Datei:Marlon.jpg"))),
                _ => Json(Seiten(Datei("File:Klein.jpg", breite: 250))),
            };
        }

        [TestMethod]
        [DataRow("\"true\"")]
        [DataRow("true")]
        [DataRow("1")]
        public async Task AFilmShowsItsPosterFirstAndSaysThatItIsProtected(string nichtFrei)
        {
            var netz = new Netz(a => Film(a, nichtFrei));
            using var suche = new Bildersuche(netz);

            var treffer = await suche.SucheAsync("Der Pate (Film) | The Godfather", CancellationToken.None);

            CollectionAssert.AreEqual(new[] { "Godfather ver1", "Marlon" }, treffer.Select(t => t.Titel).ToArray());
            StringAssert.Contains(treffer[0].Nachweis, "nur privat");
            Assert.IsFalse(treffer[1].NichtFrei || treffer[1].Nachweis.Contains("privat"));
            Assert.IsTrue(netz.Fragen.Any(f => f.Contains("en.wikipedia.org") && f.Contains("pilicense=any") && f.EndsWith("gsrsearch=The Godfather")), string.Join("\n", netz.Fragen));
        }

        [TestMethod]
        [DataRow("Der Pate | The Godfather", null)]
        [DataRow("Der Pate | The Godfather", "\"false\"")]
        [DataRow("Der Pate", "\"true\"")]
        public async Task OtherwiseTheGermanArticleStaysAhead(string worte, string? nichtFrei)
        {
            using var suche = new Bildersuche(new Netz(a => Film(a, nichtFrei)));
            Assert.AreEqual("Marlon", (await suche.SucheAsync(worte, CancellationToken.None))[0].Titel);
        }

        [TestMethod]
        public async Task OneSilentSourceDoesNotCostTheOther()
        {
            using var halb = new Bildersuche(new Netz(a => a.Host.EndsWith("wikipedia.org") ? new(HttpStatusCode.ServiceUnavailable) : Wikimedia(a)));
            Assert.AreEqual(2, (await halb.SucheAsync("Eiffelturm", CancellationToken.None)).Count);

            using var gesperrt = new Bildersuche(new Netz(_ => new(HttpStatusCode.TooManyRequests))) { Mindestpause = TimeSpan.Zero };
            var fehler = await Assert.ThrowsExactlyAsync<KiFehler>(() => gesperrt.SucheAsync("Eiffelturm", CancellationToken.None));
            StringAssert.Contains(fehler.Message, "Minute");
        }

        [TestMethod]
        public async Task AShortBrakeIsWaitedOutOnceALongOneIsReported()
        {
            HttpResponseMessage Bremse(int sekunden)
            {
                var antwort = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
                antwort.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(sekunden));
                return antwort;
            }

            var gebremst = false;
            using var kurz = new Bildersuche(new Netz(a => gebremst ? Wikimedia(a) : (gebremst = true) ? Bremse(0) : throw new InvalidOperationException())) { Mindestpause = TimeSpan.Zero };
            Assert.AreEqual(3, (await kurz.SucheAsync("Eiffelturm", CancellationToken.None)).Count);

            var netz = new Netz(_ => Bremse(3600));
            using var lang = new Bildersuche(netz);
            await Assert.ThrowsExactlyAsync<KiFehler>(() => lang.SucheAsync("Eiffelturm", CancellationToken.None));
            Assert.AreEqual(3, netz.Fragen.Count, "Jede Quelle wird nur einmal gefragt.");
        }

        [TestMethod]
        public async Task TheLargeVersionIsAskedForOnlyWhenAPictureIsTaken()
        {
            var netz = new Netz(Wikimedia);
            using var suche = new Bildersuche(netz);
            var treffer = (await suche.SucheAsync("Eiffelturm", CancellationToken.None))[0];
            Assert.IsFalse(netz.Fragen.Any(f => f.Contains("iiurlwidth=1920")));

            var bild = await suche.LadeAsync(treffer, CancellationToken.None);

            Assert.AreEqual("image/jpeg", bild.MediaType);
            Assert.IsTrue(netz.Fragen.Any(f => f.Contains("iiurlwidth=1920") && f.Contains("Tour Eiffel.jpg")));
        }

        [TestMethod]
        [DataRow("https://example.org/klein.jpg")]
        [DataRow("http://upload.wikimedia.org/klein.jpg")]
        [DataRow("https://192.168.1.1/klein.jpg")]
        [DataRow("https://upload.wikimedia.org.example.org/klein.jpg")]
        public async Task OnlyWikimediaIsEverContacted(string adresse)
        {
            var netz = new Netz(_ => Bild());
            using var suche = new Bildersuche(netz);

            await Assert.ThrowsExactlyAsync<KiFehler>(() => suche.VorschauAsync(
                new Bildtreffer("commons.wikimedia.org", "File:x.jpg", new Uri(adresse), "", "", ""), CancellationToken.None));

            Assert.AreEqual(0, netz.Fragen.Count);
        }

        [TestMethod]
        public async Task AnythingButAPictureIsRefused()
        {
            using var suche = new Bildersuche(new Netz(_ => Bild("text/html")));

            await Assert.ThrowsExactlyAsync<KiFehler>(() => suche.VorschauAsync(
                new Bildtreffer("commons.wikimedia.org", "File:x.jpg", new Uri("https://upload.wikimedia.org/x.jpg"), "", "", ""), CancellationToken.None));
        }

        // ---- Viele auf einmal (M80) ----

        /// <summary>Drei Titel: einer über Schreibweise und Weiterleitung, einer mit Plakat, einer ohne Artikel.</summary>
        private static HttpResponseMessage Buendel(Uri adresse)
        {
            var frage = Uri.UnescapeDataString(adresse.AbsoluteUri);
            var englisch = adresse.Host == "en.wikipedia.org";

            if (frage.Contains("generator=search"))
                return Json(adresse.Host == "commons.wikimedia.org" ? Seiten(Datei("File:Fund.jpg")) : Seiten());

            if (frage.Contains("pageimages"))
            {
                return Json(englisch
                    ? """{"query":{"normalized":[{"from":"eiffel tower","to":"Eiffel tower"}],"redirects":[{"from":"Eiffel tower","to":"Eiffel Tower"}],"pages":[{"title":"Unsinn","missing":true},{"title":"The Godfather","pageimage":"Godfather_ver1.jpg"},{"title":"Eiffel Tower","pageimage":"Logo.svg"}]}}"""
                    : """{"query":{"pages":[{"title":"Eiffelturm","pageimage":"Tour_Eiffel.jpg"},{"title":"Der Pate (Film)","pageimage":"Marlon.jpg"}]}}""");
            }

            return Json(englisch
                ? Seiten(Datei("File:Godfather ver1.jpg", breite: 250, nichtFrei: "\"true\""), Datei("File:Logo.svg", mime: "image/svg+xml"))
                : Seiten(Datei("Datei:Marlon.jpg"), Datei("Datei:Tour Eiffel.jpg")));
        }

        private static readonly string[] Drei = ["Eiffelturm | eiffel tower", "Der Pate (Film) | The Godfather", "Unsinn"];

        [TestMethod]
        public async Task ManyPicturesTakeFewRequests()
        {
            var netz = new Netz(Buendel);
            using var suche = new Bildersuche(netz);

            var funde = await suche.FindeAlleAsync([.. Drei, Drei[0]], CancellationToken.None);

            Assert.AreEqual("Tour Eiffel|Godfather ver1|Fund", string.Join('|', Drei.Select(w => funde[w].Titel)));
            Assert.AreEqual(4, netz.Fragen.Count(f => !f.Contains("generator=search")), "Je Wiki eine Frage nach den Artikeln und eine nach den Bildern.");
            Assert.AreEqual(3, netz.Fragen.Count(f => f.Contains("generator=search") && f.Contains("Unsinn")), "Einzeln gesucht wird nur, was fehlt.");
            Assert.IsTrue(netz.Fragen.Where(f => f.Contains("imageinfo")).All(f => f.Contains("iiurlwidth=1280")), string.Join("\n", netz.Fragen));
        }

        [TestMethod]
        public async Task ASpellingIsFollowedThroughItsRedirectsToTheArticle()
        {
            using var suche = new Bildersuche(new Netz(Buendel));

            var funde = await suche.FindeAlleAsync(["Eiffelturm in Wien | eiffel tower"], CancellationToken.None);

            Assert.AreEqual("Logo", funde.Single().Value.Titel);
        }

        [TestMethod]
        public async Task WhatTheBundlesFoundSurvivesABrakeOnTheRest()
        {
            using var suche = new Bildersuche(new Netz(a => a.AbsoluteUri.Contains("generator=search") ? new(HttpStatusCode.TooManyRequests) : Buendel(a))) { Mindestpause = TimeSpan.Zero };
            CollectionAssert.AreEquivalent(Drei[..2], (await suche.FindeAlleAsync(Drei, CancellationToken.None)).Keys.ToArray());

            using var weg = new Bildersuche(new Netz(_ => new(HttpStatusCode.ServiceUnavailable)));
            await Assert.ThrowsExactlyAsync<KiFehler>(() => weg.FindeAlleAsync(Drei, CancellationToken.None));
        }

        [TestMethod]
        [DataRow(1, false)]
        [DataRow(3, true)]
        public async Task PatienceDecidesHowOftenABrakeIsWaitedOut(int geduld, bool kommtDurch)
        {
            var bremsen = 3;
            var netz = new Netz(_ =>
            {
                if (bremsen-- <= 0)
                    return Bild();

                var antwort = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
                antwort.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.Zero);
                return antwort;
            });
            using var suche = new Bildersuche(netz) { Geduld = geduld, Mindestpause = TimeSpan.FromMilliseconds(20) };
            var treffer = new Bildtreffer("commons.wikimedia.org", "File:x.jpg", new Uri("https://upload.wikimedia.org/x.jpg"), "", "", "");

            var uhr = System.Diagnostics.Stopwatch.StartNew();

            if (kommtDurch)
            {
                Assert.AreEqual(3, (await suche.VorschauAsync(treffer, CancellationToken.None)).Inhalt.Length);
                Assert.IsTrue(uhr.ElapsedMilliseconds >= 130, $"Nur {uhr.ElapsedMilliseconds} ms gewartet: 20, 40 und 80 müssten es sein.");
            }
            else
                await Assert.ThrowsExactlyAsync<KiFehler>(() => suche.VorschauAsync(treffer, CancellationToken.None));
        }
    }
}
