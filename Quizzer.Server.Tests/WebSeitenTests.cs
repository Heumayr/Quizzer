using Microsoft.AspNetCore.Mvc.Testing;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Transfer.Server;
using Quizzer.Server.Updates;
using Quizzer.Server.Web;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;

namespace Quizzer.Server.Tests
{
    /// <summary>Browserseiten des Servers (M52): Anmeldung mit dem Quizzer-Konto, dahinter das Programm zum Herunterladen.</summary>
    [TestClass]
    public sealed class WebSeitenTests
    {
        private const string Version = "20261116-1530-bbbbbbb";
        private const string Kennwort = "Mitglieds-Kennwort-123";

        private string mediaRoot = string.Empty;

        [TestInitialize]
        public void SetUp()
        {
            mediaRoot = Path.Combine(Path.GetTempPath(), "quizzer-web-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(mediaRoot, ClientPackageStore.Folder));
        }

        [TestCleanup]
        public void TearDown() => Directory.Delete(mediaRoot, recursive: true);

        private WebApplicationFactory<Program> Factory(int authRequestsPerMinute = 1000)
            => ServerTestHost.CreateFactory(authRequestsPerMinute, new Dictionary<string, string?> { ["Quizzer:MediaRoot"] = mediaRoot });

        private byte[] Paket()
        {
            var bytes = RandomNumberGenerator.GetBytes(4096);
            File.WriteAllBytes(Path.Combine(mediaRoot, ClientPackageStore.Folder, $"Quizzer-{Version}.zip"), bytes);
            return bytes;
        }

        /// <summary>Ein Browser: https, Cookies, kein Formatkopf, Umleitungen einzeln sichtbar.</summary>
        private static HttpClient Browser(WebApplicationFactory<Program> factory, bool cookies = true)
        {
            var client = factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false,
                HandleCookies = cookies,
            });
            client.DefaultRequestHeaders.Remove(ApiInfo.SyncFormatHeader);
            return client;
        }

        private static Task<HttpResponseMessage> Sende(HttpClient browser, string pfad, Dictionary<string, string> felder, string? herkunft = "same-origin")
        {
            var anfrage = new HttpRequestMessage(HttpMethod.Post, pfad) { Content = new FormUrlEncodedContent(felder) };
            if (herkunft != null)
                anfrage.Headers.Add("Sec-Fetch-Site", herkunft);
            return browser.SendAsync(anfrage);
        }

        private static Task<HttpResponseMessage> Anmelden(HttpClient browser, string name, string kennwort = Kennwort,
            string code = "", string zu = "/download", string? herkunft = "same-origin")
            => Sende(browser, WebAnmeldung.AnmeldenPfad, new() { ["name"] = name, ["kennwort"] = kennwort, ["code"] = code, ["zu"] = zu }, herkunft);

        private static async Task<(HttpClient Browser, HttpClient Api, TokenResponse Tokens)> AngemeldetAsync(WebApplicationFactory<Program> factory)
        {
            var (api, tokens) = await ServerTestHost.NewMemberAsync(factory, "web");
            var browser = Browser(factory);
            var antwort = await Anmelden(browser, tokens.Account.UserName);
            Assert.AreEqual(HttpStatusCode.SeeOther, antwort.StatusCode, await antwort.Content.ReadAsStringAsync());
            Assert.AreEqual(HttpStatusCode.OK, (await browser.GetAsync(DownloadSeite.Pfad)).StatusCode);
            return (browser, api, tokens);
        }

        private static void ZurAnmeldung(HttpResponseMessage antwort, string zu = "%2Fdownload")
        {
            Assert.AreEqual(HttpStatusCode.Redirect, antwort.StatusCode);
            StringAssert.EndsWith(antwort.Headers.Location!.ToString(), "/anmelden?zu=" + zu);
        }

        [TestMethod]
        public async Task WithoutSigningInBothRoutesLeadToTheLoginForm()
        {
            Paket();
            await using var factory = Factory();
            var browser = Browser(factory);

            Assert.AreEqual("/download", (await browser.GetAsync("/")).Headers.Location!.ToString());
            ZurAnmeldung(await browser.GetAsync(DownloadSeite.Pfad));
            ZurAnmeldung(await browser.GetAsync(DownloadSeite.PaketPfad), "%2Fdownload%2Fpaket");

            var formular = await browser.GetAsync("/anmelden?zu=%2Fdownload");
            Assert.AreEqual(HttpStatusCode.OK, formular.StatusCode);
            StringAssert.Contains(await formular.Content.ReadAsStringAsync(), "name=\"kennwort\"");
            Assert.AreEqual(WebSeite.Csp, formular.Headers.GetValues("Content-Security-Policy").Single());

            var stil = await browser.GetAsync(WebSeite.StilPfad);
            Assert.AreEqual("text/css", stil.Content.Headers.ContentType!.MediaType);
        }

        [TestMethod]
        public async Task AfterSigningInThePackageIsServedUnderItsName()
        {
            var bytes = Paket();
            await using var factory = Factory();
            var (browser, _, tokens) = await AngemeldetAsync(factory);

            var seite = await browser.GetStringAsync(DownloadSeite.Pfad);
            StringAssert.Contains(seite, "16. November 2026");
            StringAssert.Contains(seite, tokens.Account.UserName);
            StringAssert.Contains(seite, Convert.ToHexString(SHA256.HashData(bytes)));

            var paket = await browser.GetAsync(DownloadSeite.PaketPfad);
            Assert.AreEqual(HttpStatusCode.OK, paket.StatusCode);
            Assert.AreEqual($"Quizzer-{Version}.zip", paket.Content.Headers.ContentDisposition!.FileName);
            CollectionAssert.AreEqual(bytes, await paket.Content.ReadAsByteArrayAsync());
        }

        [TestMethod]
        public async Task WithoutAPackageThePageSaysSo()
        {
            await using var factory = Factory();
            var (browser, _, _) = await AngemeldetAsync(factory);

            var seite = await browser.GetStringAsync(DownloadSeite.Pfad);
            StringAssert.Contains(seite, "Zurzeit liegt kein Programm");
            Assert.IsFalse(seite.Contains(DownloadSeite.PaketPfad, StringComparison.Ordinal));
        }

        [TestMethod]
        public async Task TheCookieIsLockedDown()
        {
            await using var factory = Factory();
            var (_, tokens) = await ServerTestHost.NewMemberAsync(factory, "web");

            var cookie = (await Anmelden(Browser(factory), tokens.Account.UserName)).Headers.GetValues("Set-Cookie").Single().ToLowerInvariant();

            StringAssert.StartsWith(cookie, "__host-quizzer=");
            foreach (var merkmal in new[] { "; path=/", "; secure", "; httponly", "; samesite=lax", "; expires=" })
                StringAssert.Contains(cookie, merkmal);
            Assert.IsFalse(cookie.Contains("domain=", StringComparison.Ordinal));
        }

        [TestMethod]
        public async Task AWrongPasswordAndAnUnknownNameLookTheSame()
        {
            await using var factory = Factory();
            var (_, tokens) = await ServerTestHost.NewMemberAsync(factory, "web");

            foreach (var name in new[] { tokens.Account.UserName, "gibt-es-nicht" })
            {
                var antwort = await Anmelden(Browser(factory), name, "falsches-Kennwort-1");
                Assert.AreEqual(HttpStatusCode.Unauthorized, antwort.StatusCode);
                StringAssert.Contains(await antwort.Content.ReadAsStringAsync(), WebAnmeldung.Fehlgeschlagen);
                Assert.IsFalse(antwort.Headers.Contains("Set-Cookie"));
            }
        }

        [TestMethod]
        public async Task AnAccountWithTwoFactorNeedsItsCode()
        {
            await using var factory = Factory();
            var browser = Browser(factory);

            var ohne = await Anmelden(browser, ServerTestHost.AdminUser, ServerTestHost.AdminPassword);
            Assert.AreEqual(HttpStatusCode.Unauthorized, ohne.StatusCode);
            StringAssert.Contains(WebUtility.HtmlDecode(await ohne.Content.ReadAsStringAsync()), WebAnmeldung.CodeNoetig);

            var mit = await Anmelden(browser, ServerTestHost.AdminUser, ServerTestHost.AdminPassword, ServerTestHost.NextAdminCode());
            Assert.AreEqual(HttpStatusCode.SeeOther, mit.StatusCode);
            Assert.AreEqual(HttpStatusCode.OK, (await browser.GetAsync(DownloadSeite.Pfad)).StatusCode);
        }

        /// <summary>TOTP richtet ein neuer Admin erst im Programm ein - also muss er es vorher laden koennen.</summary>
        [TestMethod]
        public async Task ANewAdminWithoutTwoFactorCanDownload()
        {
            Paket();
            await using var factory = Factory();
            var admin = ServerTestHost.Authorized(factory, await ServerTestHost.LoginAsync(factory.CreateClient(), ServerTestHost.AdminUser, ServerTestHost.AdminPassword));
            var name = "neu-" + Guid.NewGuid().ToString("N")[..6];
            (await admin.PostAsJsonAsync("/api/v1/accounts", new CreateAccountRequest(name, Kennwort, AccountRole.Admin, null, name))).EnsureSuccessStatusCode();

            var browser = Browser(factory);
            await Anmelden(browser, name);

            Assert.AreEqual(HttpStatusCode.OK, (await browser.GetAsync(DownloadSeite.PaketPfad)).StatusCode);
        }

        /// <summary>Beide Richtungen: das Cookie oeffnet keine API, der Ausweis des WPF keine Seite.</summary>
        [TestMethod]
        public async Task WebSessionAndApiTokenDoNotOpenEachOthersDoor()
        {
            await using var factory = Factory();
            var (_, tokens) = await ServerTestHost.NewMemberAsync(factory, "web");
            var cookie = (await Anmelden(Browser(factory), tokens.Account.UserName)).Headers.GetValues("Set-Cookie").Single().Split(';')[0];
            var webAusweis = cookie[(cookie.IndexOf('=') + 1)..];

            var api = factory.CreateClient();
            api.DefaultRequestHeaders.Add("Cookie", cookie);
            Assert.AreEqual(HttpStatusCode.Unauthorized, (await api.GetAsync("/api/v1/me")).StatusCode, "Cookie an der API");
            api.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", webAusweis);
            Assert.AreEqual(HttpStatusCode.Unauthorized, (await api.GetAsync("/api/v1/me")).StatusCode, "Web-Ausweis als Bearer");

            var seite = Browser(factory, cookies: false);
            seite.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
            ZurAnmeldung(await seite.GetAsync(DownloadSeite.Pfad));
            seite.DefaultRequestHeaders.Add("Cookie", $"{WebAnmeldung.CookieName}={tokens.AccessToken}");
            ZurAnmeldung(await seite.GetAsync(DownloadSeite.Pfad));
        }

        /// <summary>Das Cookie von vorher gilt nach dem Abmelden auch dann nicht, wenn es jemand aufgehoben hat.</summary>
        [TestMethod]
        public async Task SigningOutEndsTheSessionOnTheServer()
        {
            await using var factory = Factory();
            var (_, tokens) = await ServerTestHost.NewMemberAsync(factory, "web");
            var browser = Browser(factory, cookies: false);
            var cookie = (await Anmelden(browser, tokens.Account.UserName)).Headers.GetValues("Set-Cookie").Single().Split(';')[0];
            browser.DefaultRequestHeaders.Add("Cookie", cookie);
            Assert.AreEqual(HttpStatusCode.OK, (await browser.GetAsync(DownloadSeite.Pfad)).StatusCode);

            Assert.AreEqual(HttpStatusCode.Forbidden, (await Sende(browser, WebAnmeldung.AbmeldenPfad, [], "cross-site")).StatusCode);
            Assert.AreEqual(HttpStatusCode.OK, (await browser.GetAsync(DownloadSeite.Pfad)).StatusCode);

            Assert.AreEqual(HttpStatusCode.SeeOther, (await Sende(browser, WebAnmeldung.AbmeldenPfad, [])).StatusCode);
            ZurAnmeldung(await browser.GetAsync(DownloadSeite.Pfad));
        }

        [TestMethod]
        public async Task ANewPasswordOrALockEndsTheSession()
        {
            await using var factory = Factory();

            var (browser, api, _) = await AngemeldetAsync(factory);
            (await api.PostAsJsonAsync("/api/v1/me/password", new ChangePasswordRequest(Kennwort, "Neues-Kennwort-4567"))).EnsureSuccessStatusCode();
            ZurAnmeldung(await browser.GetAsync(DownloadSeite.Pfad));

            var (gesperrt, _, tokens) = await AngemeldetAsync(factory);
            var admin = ServerTestHost.Authorized(factory, await ServerTestHost.LoginAsync(factory.CreateClient(), ServerTestHost.AdminUser, ServerTestHost.AdminPassword));
            (await admin.PutAsJsonAsync($"/api/v1/accounts/{tokens.Account.AccountId}", new UpdateAccountRequest(null, null, true))).EnsureSuccessStatusCode();
            ZurAnmeldung(await gesperrt.GetAsync(DownloadSeite.Pfad));
        }

        [TestMethod]
        [DataRow("cross-site", null, false)]
        [DataRow("same-site", null, false)]
        [DataRow(null, null, false)]
        [DataRow(null, "null", false)]
        [DataRow(null, "https://boese.example", false)]
        [DataRow("cross-site", "https://localhost", false)]
        [DataRow(null, "https://localhost", true)]
        [DataRow("same-origin", "null", true)]
        public async Task OnlyTheOwnFormMaySignIn(string? fetchSite, string? origin, bool erlaubt)
        {
            await using var factory = Factory();
            var (_, tokens) = await ServerTestHost.NewMemberAsync(factory, "web");
            var browser = Browser(factory);
            if (origin != null)
                browser.DefaultRequestHeaders.TryAddWithoutValidation("Origin", origin);

            var antwort = await Anmelden(browser, tokens.Account.UserName, herkunft: fetchSite);

            Assert.AreEqual(erlaubt ? HttpStatusCode.SeeOther : HttpStatusCode.Forbidden, antwort.StatusCode);
        }

        [TestMethod]
        [DataRow("/download/paket", "/download/paket")]
        [DataRow("//boese.example", "/download")]
        [DataRow("/\\boese.example", "/download")]
        [DataRow("https://boese.example", "/download")]
        [DataRow("/download\n", "/download")]
        [DataRow("", "/download")]
        [DataRow(null, "/download")]
        public void TheReturnPathStaysOnThisServer(string? zu, string erwartet) => Assert.AreEqual(erwartet, WebAnmeldung.Ziel(zu));

        [TestMethod]
        public async Task TheTypedNameIsEscaped()
        {
            await using var factory = Factory();

            var seite = await (await Anmelden(Browser(factory), "\"><script>x</script>")).Content.ReadAsStringAsync();

            Assert.IsFalse(seite.Contains("<script", StringComparison.OrdinalIgnoreCase));
            StringAssert.Contains(seite, "&lt;script&gt;");
        }

        [TestMethod]
        public async Task TheLoginBrakeAnswersWithAPage()
        {
            await using var factory = Factory(authRequestsPerMinute: 2);
            var browser = Browser(factory);
            HttpResponseMessage letzte = null!;
            for (var i = 0; i < 3; i++)
                letzte = await Anmelden(browser, "gibt-es-nicht");

            Assert.AreEqual(HttpStatusCode.TooManyRequests, letzte.StatusCode);
            StringAssert.Contains(await letzte.Content.ReadAsStringAsync(), "Zu viele Versuche");
        }
    }
}
