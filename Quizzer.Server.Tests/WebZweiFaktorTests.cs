using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Transfer.Server;
using Quizzer.Server.Auth;
using Quizzer.Server.Web;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.RegularExpressions;
using static Quizzer.Server.Tests.WebSeitenTests;

namespace Quizzer.Server.Tests
{
    /// <summary>
    /// Der zweite Schritt der Browser-Anmeldung (M73): Code oder Einrichten. Je Missbrauchsfall ein Test - was der
    /// Zwischenausweis nicht darf, wer nicht ueberspringen darf, was ein falscher Code kostet.
    /// </summary>
    [TestClass]
    public sealed partial class WebZweiFaktorTests
    {
        private const string Code = WebZweiFaktor.CodePfad;
        private const string Einrichten = WebZweiFaktor.EinrichtenPfad;

        [GeneratedRegex("<code>([A-Z2-7 ]+)</code>")]
        private static partial Regex SchluesselMuster();

        private static WebApplicationFactory<Program> Factory(int authRequestsPerMinute = 1000) => ServerTestHost.CreateFactory(authRequestsPerMinute);

        private static async Task<string> NeuerAdminAsync(WebApplicationFactory<Program> factory)
        {
            var admin = ServerTestHost.Authorized(factory, await ServerTestHost.LoginAsync(factory.CreateClient(), ServerTestHost.AdminUser, ServerTestHost.AdminPassword));
            var name = "neu-" + Guid.NewGuid().ToString("N")[..6];
            (await admin.PostAsJsonAsync("/api/v1/accounts", new CreateAccountRequest(name, Kennwort, AccountRole.Admin, null, name))).EnsureSuccessStatusCode();
            return name;
        }

        /// <summary>Ein Mitglied mit eingerichtetem Zwei-Faktor; der Ausweis gilt nach dem Einrichten weiter an der API.</summary>
        private static async Task<(string Name, byte[] Geheimnis, TotpConfirmResponse Bestaetigt)> MitZweiFaktorAsync(WebApplicationFactory<Program> factory)
        {
            var (api, tokens) = await ServerTestHost.NewMemberAsync(factory, "zwei");
            var (geheimnis, bestaetigt) = await ServerTestHost.EnableTotpAsync(api);
            return (tokens.Account.UserName, geheimnis, bestaetigt);
        }

        private static void Weiter(HttpResponseMessage antwort, string pfad, string zu = "%2Fdownload")
        {
            Assert.AreEqual(HttpStatusCode.SeeOther, antwort.StatusCode);
            Assert.AreEqual($"{pfad}?zu={zu}", antwort.Headers.Location!.ToString());
        }

        private static async Task<byte[]> SchluesselAsync(HttpResponseMessage seite)
            => Totp.FromBase32(SchluesselMuster().Match(await seite.Content.ReadAsStringAsync()).Groups[1].Value.Replace(" ", string.Empty));

        /// <summary>Ein Ausweis mit dem Schluessel der Tests - fuer das, was der Server nie ausstellt.</summary>
        private static string Ausweis(string empfaenger, DateTime ablauf, byte[]? schluessel = null, params Claim[] ansprueche)
        {
            schluessel ??= [.. new byte[32].Select((_, i) => (byte)(i * 7 + 3))];
            return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken("quizzer-server", empfaenger, ansprueche,
                ablauf.AddMinutes(-20), ablauf, new SigningCredentials(new SymmetricSecurityKey(schluessel), SecurityAlgorithms.HmacSha256)));
        }

        private static HttpClient MitSchrittCookie(WebApplicationFactory<Program> factory, string wert)
        {
            var browser = Browser(factory, cookies: false);
            browser.DefaultRequestHeaders.Add("Cookie", $"{WebZweiFaktor.SchrittCookie}={wert}");
            return browser;
        }

        /// <summary>Immer zwei Schritte: das Kennwort allein gibt keine Sitzung, auch nicht mit einem mitgeschickten Code.</summary>
        [TestMethod]
        public async Task ThePasswordAloneNeverOpensASession()
        {
            await using var factory = Factory();
            var (_, ohne) = await ServerTestHost.NewMemberAsync(factory, "ohne");
            var (mit, geheimnis, _) = await MitZweiFaktorAsync(factory);

            var ohneBrowser = Browser(factory);
            var ohneAntwort = await Anmelden(ohneBrowser, ohne.Account.UserName);
            Weiter(ohneAntwort, Einrichten);
            Assert.IsNull(Gesetzt(ohneAntwort));
            ZurAnmeldung(await ohneBrowser.GetAsync(DownloadSeite.Pfad));

            var mitBrowser = Browser(factory);
            var mitAntwort = await Sende(mitBrowser, WebAnmeldung.AnmeldenPfad,
                new() { ["name"] = mit, ["kennwort"] = Kennwort, ["code"] = ServerTestHost.NextCode(geheimnis), ["zu"] = "/download" });
            Weiter(mitAntwort, Code);
            Assert.IsNull(Gesetzt(mitAntwort));
            ZurAnmeldung(await mitBrowser.GetAsync(DownloadSeite.Pfad));
        }

        /// <summary>Der Zwischenausweis ist kein Zugang: nicht als Sitzung im Browser, nicht als Ausweis an der API.</summary>
        [TestMethod]
        public async Task TheStepTokenOpensNothingByItself()
        {
            await using var factory = Factory();
            var (_, tokens) = await ServerTestHost.NewMemberAsync(factory, "ohne");
            var schritt = Gesetzt(await Anmelden(Browser(factory), tokens.Account.UserName), WebZweiFaktor.SchrittCookie)!.Split(';')[0];
            var wert = schritt[(schritt.IndexOf('=') + 1)..];

            var browser = Browser(factory, cookies: false);
            browser.DefaultRequestHeaders.Add("Cookie", $"{WebAnmeldung.CookieName}={wert}");
            ZurAnmeldung(await browser.GetAsync(DownloadSeite.Pfad));

            var api = factory.CreateClient();
            api.DefaultRequestHeaders.Authorization = new("Bearer", wert);
            Assert.AreEqual(HttpStatusCode.Unauthorized, (await api.GetAsync("/api/v1/me")).StatusCode);
        }

        /// <summary>Ohne Zwischenausweis, mit fremdem Ausweis oder mit gefaelschtem fuehrt jeder Weg zum ersten Schritt.</summary>
        [TestMethod]
        public async Task WithoutAValidStepTokenEveryWayLeadsBackToStepOne()
        {
            await using var factory = Factory();
            var (_, tokens) = await ServerTestHost.NewMemberAsync(factory, "ohne");
            var sitzung = Gesetzt(await AnmeldenOhneZweiFaktor(Browser(factory), tokens.Account.UserName))!.Split(';')[0];
            var gleich = DateTime.UtcNow.AddMinutes(5);
            var konto = new Claim("sub", tokens.Account.AccountId.ToString());

            var werte = new Dictionary<string, string?>
            {
                ["keiner"] = null,
                ["Unsinn"] = "kein-ausweis",
                ["Sitzung als Zwischenausweis"] = sitzung[(sitzung.IndexOf('=') + 1)..],
                ["Ausweis des WPF"] = tokens.AccessToken,
                ["fremder Schluessel"] = Ausweis(TokenService.StepAudience, gleich, new byte[32], konto),
                ["abgelaufen"] = Ausweis(TokenService.StepAudience, DateTime.UtcNow.AddMinutes(-5), null, konto),
            };

            foreach (var (fall, wert) in werte)
            {
                var browser = wert == null ? Browser(factory, cookies: false) : MitSchrittCookie(factory, wert);

                Weiter(await browser.GetAsync(Code + "?zu=%2Fdownload"), WebAnmeldung.AnmeldenPfad);
                Weiter(await browser.GetAsync(Einrichten + "?zu=%2Fdownload"), WebAnmeldung.AnmeldenPfad);

                foreach (var pfad in new[] { Code, Einrichten })
                {
                    var antwort = await Sende(browser, pfad, new() { ["code"] = "123456", ["ohne"] = "1", ["zu"] = "/download" });
                    Weiter(antwort, WebAnmeldung.AnmeldenPfad);
                    Assert.IsNull(Gesetzt(antwort), fall);
                }
            }

            // Gegenprobe: derselbe selbst gebaute Ausweis, nur nicht abgelaufen, kommt durch - es liegt also am Ablauf.
            var gueltig = MitSchrittCookie(factory, Ausweis(TokenService.StepAudience, gleich, null, konto, new Claim("role", "Member")));
            Assert.AreEqual(HttpStatusCode.OK, (await gueltig.GetAsync(Einrichten)).StatusCode);
        }

        [TestMethod]
        public async Task TheRightCodeOrARecoveryCodeSignsIn()
        {
            await using var factory = Factory();
            var (name, geheimnis, bestaetigt) = await MitZweiFaktorAsync(factory);

            foreach (var code in new[] { ServerTestHost.NextCode(geheimnis), bestaetigt.RecoveryCodes[0] })
            {
                var browser = Browser(factory);
                Weiter(await Anmelden(browser, name, zu: "/download/paket"), Code, "%2Fdownload%2Fpaket");

                var seite = await browser.GetAsync(Code + "?zu=%2Fdownload%2Fpaket");
                Assert.AreEqual(HttpStatusCode.OK, seite.StatusCode);
                StringAssert.Contains(await seite.Content.ReadAsStringAsync(), "name=\"code\"");

                var antwort = await Sende(browser, Code, new() { ["code"] = code, ["zu"] = "/download/paket" });
                Assert.AreEqual(HttpStatusCode.SeeOther, antwort.StatusCode, await antwort.Content.ReadAsStringAsync());
                Assert.AreEqual("/download/paket", antwort.Headers.Location!.ToString());
                Assert.IsNotNull(Gesetzt(antwort));
                Assert.AreEqual(HttpStatusCode.OK, (await browser.GetAsync(DownloadSeite.Pfad)).StatusCode);

                // Der Zwischenausweis hat ausgedient: der zweite Schritt fuehrt wieder nach vorn.
                Weiter(await browser.GetAsync(Code + "?zu=%2Fdownload"), WebAnmeldung.AnmeldenPfad);
            }
        }

        /// <summary>Ein falscher Code kostet wie ein falsches Kennwort: nach der Schwelle sperrt das Konto, auch fuer den richtigen.</summary>
        [TestMethod]
        public async Task AWrongCodeCountsTowardsTheLock()
        {
            await using var factory = Factory();
            var (name, geheimnis, _) = await MitZweiFaktorAsync(factory);
            var browser = Browser(factory);
            Weiter(await Anmelden(browser, name), Code);

            for (var i = 0; i < 5; i++)
            {
                var falsch = await Sende(browser, Code, new() { ["code"] = "000000", ["zu"] = "/download" });
                Assert.AreEqual(HttpStatusCode.Unauthorized, falsch.StatusCode);
                StringAssert.Contains(await falsch.Content.ReadAsStringAsync(), WebZweiFaktor.CodeFalsch);
                Assert.IsNull(Gesetzt(falsch));
            }

            var richtig = await Sende(browser, Code, new() { ["code"] = ServerTestHost.NextCode(geheimnis), ["zu"] = "/download" });
            Assert.AreEqual(HttpStatusCode.Unauthorized, richtig.StatusCode, "gesperrt: auch der richtige Code oeffnet nichts");
            Assert.IsNull(Gesetzt(richtig));

            var vorn = await Anmelden(Browser(factory), name);
            Assert.AreEqual(HttpStatusCode.Unauthorized, vorn.StatusCode, "gesperrt: auch das richtige Kennwort nicht");
        }

        /// <summary>Wer das Kennwort seit dem ersten Schritt gewechselt hat, hat dem Zwischenausweis den Boden entzogen.</summary>
        [TestMethod]
        public async Task ANewPasswordVoidsTheStepToken()
        {
            await using var factory = Factory();

            var (name, geheimnis, bestaetigt) = await MitZweiFaktorAsync(factory);
            var mit = Browser(factory);
            Weiter(await Anmelden(mit, name), Code);
            (await ServerTestHost.Authorized(factory, bestaetigt.Tokens).PostAsJsonAsync("/api/v1/me/password",
                new ChangePasswordRequest(Kennwort, "Neues-Kennwort-4567"))).EnsureSuccessStatusCode();

            var antwort = await Sende(mit, Code, new() { ["code"] = ServerTestHost.NextCode(geheimnis), ["zu"] = "/download" });
            Assert.AreEqual(HttpStatusCode.Unauthorized, antwort.StatusCode);
            Assert.IsNull(Gesetzt(antwort));

            var (api, tokens) = await ServerTestHost.NewMemberAsync(factory, "ohne");
            var ohne = Browser(factory);
            Weiter(await Anmelden(ohne, tokens.Account.UserName), Einrichten);
            (await api.PostAsJsonAsync("/api/v1/me/password", new ChangePasswordRequest(Kennwort, "Neues-Kennwort-4567"))).EnsureSuccessStatusCode();

            await Sende(ohne, Einrichten, new() { ["ohne"] = "1", ["zu"] = "/download" });
            ZurAnmeldung(await ohne.GetAsync(DownloadSeite.Pfad));
        }

        /// <summary>Fuer Admins ist das Einrichten Pflicht: kein Knopf zum Ueberspringen, und der Weg dahinter ist zu.</summary>
        [TestMethod]
        public async Task AnAdminWithoutTwoFactorCannotSkip()
        {
            await using var factory = Factory();
            var name = await NeuerAdminAsync(factory);
            var browser = Browser(factory);
            Weiter(await Anmelden(browser, name), Einrichten);

            var seite = WebUtility.HtmlDecode(await (await browser.GetAsync(Einrichten)).Content.ReadAsStringAsync());
            StringAssert.Contains(seite, WebZweiFaktor.AdminPflicht);
            Assert.IsFalse(seite.Contains("name=\"ohne\"", StringComparison.Ordinal));

            var antwort = await Sende(browser, Einrichten, new() { ["ohne"] = "1", ["zu"] = "/download" });
            Assert.AreEqual(HttpStatusCode.Forbidden, antwort.StatusCode);
            Assert.IsNull(Gesetzt(antwort));
            ZurAnmeldung(await browser.GetAsync(DownloadSeite.Pfad));
        }

        /// <summary>
        /// Die zweite Sperre hinter dem Formular: selbst eine gueltige Browsersitzung eines Admins ohne Zwei-Faktor
        /// (etwa von vor M73) oeffnet keine Seite, sondern fuehrt zur Anmeldung.
        /// </summary>
        [TestMethod]
        public async Task AWebSessionOfAnAdminWithoutTwoFactorOpensNoPage()
        {
            await using var factory = Factory();
            var name = await NeuerAdminAsync(factory);
            var tokens = await ServerTestHost.LoginAsync(factory.CreateClient(), name, Kennwort);
            var (sitzung, _) = factory.Services.GetRequiredService<TokenService>().CreateWebToken(tokens);

            var browser = Browser(factory, cookies: false);
            browser.DefaultRequestHeaders.Add("Cookie", $"{WebAnmeldung.CookieName}={sitzung}");

            ZurAnmeldung(await browser.GetAsync(DownloadSeite.Pfad));
            ZurAnmeldung(await browser.GetAsync(DownloadSeite.PaketPfad), "%2Fdownload%2Fpaket");
        }

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task TwoFactorIsSetUpOnThePage(bool admin)
        {
            await using var factory = Factory();
            var name = admin ? await NeuerAdminAsync(factory) : (await ServerTestHost.NewMemberAsync(factory, "ohne")).Tokens.Account.UserName;
            var browser = Browser(factory);
            Weiter(await Anmelden(browser, name), Einrichten);

            var seite = await browser.GetAsync(Einrichten);
            var text = await seite.Content.ReadAsStringAsync();
            Assert.AreEqual(WebSeite.Csp, seite.Headers.GetValues("Content-Security-Policy").Single());
            StringAssert.Contains(seite.Headers.CacheControl!.ToString(), "no-store");
            StringAssert.Contains(text, "<svg class=\"qr\"");
            StringAssert.Contains(text, "href=\"otpauth://totp/");
            Assert.AreEqual(!admin, text.Contains("name=\"ohne\"", StringComparison.Ordinal));
            var geheimnis = await SchluesselAsync(seite);

            // Ein falscher Code laesst alles, wie es ist - und zeigt denselben Schluessel noch einmal.
            var falsch = await Sende(browser, Einrichten, new() { ["code"] = "000000", ["zu"] = "/download" });
            Assert.AreEqual(HttpStatusCode.BadRequest, falsch.StatusCode);
            Assert.IsNull(Gesetzt(falsch));
            CollectionAssert.AreEqual(geheimnis, await SchluesselAsync(falsch));
            ZurAnmeldung(await browser.GetAsync(DownloadSeite.Pfad));

            var fertig = await Sende(browser, Einrichten, new() { ["code"] = ServerTestHost.NextCode(geheimnis), ["zu"] = "/download" });
            var codes = await fertig.Content.ReadAsStringAsync();
            Assert.AreEqual(HttpStatusCode.OK, fertig.StatusCode, codes);
            StringAssert.Contains(fertig.Headers.CacheControl!.ToString(), "no-store");
            StringAssert.Contains(codes, "Wiederherstellungscodes");
            Assert.IsTrue(Regex.Matches(codes, "<li><code>").Count >= 5, "Wiederherstellungscodes stehen auf der Seite");
            Assert.IsNotNull(Gesetzt(fertig));
            Assert.AreEqual(HttpStatusCode.OK, (await browser.GetAsync(DownloadSeite.Pfad)).StatusCode);

            // Ab jetzt verlangt die Anmeldung den Code - der zweite Schritt ist die Codeseite, mit dem Schluessel von eben.
            var wieder = Browser(factory);
            Weiter(await Anmelden(wieder, name), Code);
            Assert.AreEqual(HttpStatusCode.SeeOther, (await Sende(wieder, Code, new() { ["code"] = ServerTestHost.NextCode(geheimnis), ["zu"] = "/download" })).StatusCode);
        }

        /// <summary>Ein Mitglied darf ohne Zwei-Faktor weiter; das Ziel reist geprueft durch beide Schritte.</summary>
        [TestMethod]
        [DataRow("/download/paket", "/download/paket")]
        [DataRow("//boese.example", "/download")]
        public async Task AMemberMaySkipAndLandsWhereItWanted(string zu, string ziel)
        {
            await using var factory = Factory();
            var (_, tokens) = await ServerTestHost.NewMemberAsync(factory, "ohne");
            var browser = Browser(factory);

            Weiter(await Anmelden(browser, tokens.Account.UserName, zu: zu), Einrichten, Uri.EscapeDataString(ziel));
            var antwort = await Sende(browser, Einrichten, new() { ["ohne"] = "1", ["zu"] = zu });

            Assert.AreEqual(HttpStatusCode.SeeOther, antwort.StatusCode);
            Assert.AreEqual(ziel, antwort.Headers.Location!.ToString());
            Assert.AreEqual(HttpStatusCode.OK, (await browser.GetAsync(DownloadSeite.Pfad)).StatusCode);
        }

        /// <summary>Jedes Konto bekommt seine Seite: mit Zwei-Faktor gibt es kein Einrichten und kein Ueberspringen, ohne keinen Code.</summary>
        [TestMethod]
        public async Task EachAccountIsSentToItsOwnSecondStep()
        {
            await using var factory = Factory();

            var (name, _, _) = await MitZweiFaktorAsync(factory);
            var mit = Browser(factory);
            Weiter(await Anmelden(mit, name), Code);
            Weiter(await mit.GetAsync(Einrichten + "?zu=%2Fdownload"), Code);
            var uebersprungen = await Sende(mit, Einrichten, new() { ["ohne"] = "1", ["zu"] = "/download" });
            Weiter(uebersprungen, Code);
            Assert.IsNull(Gesetzt(uebersprungen));

            var (_, tokens) = await ServerTestHost.NewMemberAsync(factory, "ohne");
            var ohne = Browser(factory);
            Weiter(await Anmelden(ohne, tokens.Account.UserName), Einrichten);
            Weiter(await ohne.GetAsync(Code + "?zu=%2Fdownload"), Einrichten);
            Weiter(await Sende(ohne, Code, new() { ["code"] = "123456", ["zu"] = "/download" }), Einrichten);
        }

        [TestMethod]
        [DataRow(Code)]
        [DataRow(Einrichten)]
        public async Task OnlyTheOwnFormMayTakeTheSecondStep(string pfad)
        {
            await using var factory = Factory();
            var (_, tokens) = await ServerTestHost.NewMemberAsync(factory, "ohne");
            var browser = Browser(factory);
            Weiter(await Anmelden(browser, tokens.Account.UserName), Einrichten);

            var antwort = await Sende(browser, pfad, new() { ["ohne"] = "1", ["code"] = "123456", ["zu"] = "/download" }, "cross-site");

            Assert.AreEqual(HttpStatusCode.Forbidden, antwort.StatusCode);
            Assert.IsNull(Gesetzt(antwort));
            ZurAnmeldung(await browser.GetAsync(DownloadSeite.Pfad));
        }

        /// <summary>Der zweite Schritt ist gebremst wie der erste - sonst liesse sich der Code dort durchprobieren.</summary>
        [TestMethod]
        [DataRow(Code)]
        [DataRow(Einrichten)]
        public async Task TheSecondStepIsBrakedToo(string pfad)
        {
            await using var factory = Factory(authRequestsPerMinute: 3);
            var browser = Browser(factory);
            HttpResponseMessage letzte = null!;
            for (var i = 0; i < 4; i++)
                letzte = await Sende(browser, pfad, new() { ["code"] = "000000", ["zu"] = "/download" });

            Assert.AreEqual(HttpStatusCode.TooManyRequests, letzte.StatusCode);
        }
    }
}
