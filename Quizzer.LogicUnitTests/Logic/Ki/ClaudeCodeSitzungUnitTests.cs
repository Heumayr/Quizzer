using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Logic.Ki;
using System.Text.Json;
using System.Threading.Channels;

namespace Quizzer.LogicUnitTests.Logic.Ki
{
    /// <summary>
    /// M71: die Sitzung mit Claude Code gegen einen nachgestellten Prozess. Das Zeilenformat ist an Claude Code 2.1.358
    /// abgelesen (Eingabe, <c>result</c>-Zeile, „Not logged in").
    /// </summary>
    [TestClass]
    public sealed class ClaudeCodeSitzungUnitTests
    {
        private const string Entwurf = """{"entwuerfe":[],"hinweise":["ok"]}""";
        private const string Erfolg = """{"type":"result","subtype":"success","is_error":false,"result":"x","structured_output":{"entwuerfe":[],"hinweise":["ok"]}}""";
        private const string Zwischenzeile = """{"type":"assistant","message":{"content":[]}}""";

        private readonly List<Prozess> prozesse = [];

        private static KiAuftrag Auftrag(string nutzer = "Thema: Vulkane", params KiBild[] bilder) => new("Du entwirfst.", nutzer, bilder, KiAuftragsbau.Schema());

        private ClaudeCodeSitzung Sitzung(Func<string, string?[]> antwort, TimeSpan? frist = null) => new(_ =>
        {
            var p = new Prozess(antwort);
            prozesse.Add(p);
            return p;
        }, frist ?? TimeSpan.FromSeconds(30));

        [TestMethod]
        public async Task NothingStartsBeforeTheFirstRequestAndLaterOnesUseTheSameProcess()
        {
            using var sitzung = Sitzung(_ => [Zwischenzeile, Erfolg]);
            Assert.AreEqual(0, prozesse.Count);

            Assert.AreEqual(Entwurf, await sitzung.ErzeugeAsync(Auftrag("eins"), CancellationToken.None));
            Assert.AreEqual(Entwurf, await sitzung.ErzeugeAsync(Auftrag("zwei"), CancellationToken.None));

            Assert.AreEqual(2, prozesse.Single().Gelesen.Count);
            StringAssert.Contains(prozesse[0].Gelesen[1], "zwei");
        }

        [TestMethod]
        public async Task TheSessionStartsAfreshBeforeItsHistoryGrowsTooLong()
        {
            using var sitzung = Sitzung(_ => [Erfolg]);

            for (var i = 0; i <= ClaudeCodeSitzung.MaxAuftraege; i++)
                await sitzung.ErzeugeAsync(Auftrag(), CancellationToken.None);

            Assert.AreEqual(2, prozesse.Count);
            Assert.IsTrue(prozesse[0].Beendet);
            Assert.AreEqual(1, prozesse[1].Gelesen.Count);
        }

        /// <summary>M81: Systemtext und Schema nimmt Claude Code nur beim Start - mit den alten antwortete es auf die falsche Bitte.</summary>
        [TestMethod]
        public async Task AnotherSystemTextGetsItsOwnProcess()
        {
            using var sitzung = Sitzung(_ => [Erfolg]);

            await sitzung.ErzeugeAsync(Auftrag(), CancellationToken.None);
            await sitzung.ErzeugeAsync(Auftrag() with { System = "Du prüfst." }, CancellationToken.None);
            Assert.IsTrue(prozesse[0].Beendet && prozesse.Count == 2, "Der zweite Auftrag lief mit dem alten Systemtext.");

            await sitzung.ErzeugeAsync(Auftrag() with { System = "Du prüfst." }, CancellationToken.None);
            Assert.AreEqual(2, prozesse.Count);
        }

        [TestMethod]
        public async Task CancellingEndsTheProcessAndTheNextRequestGetsANewOne()
        {
            using var abbruch = new CancellationTokenSource();
            using var sitzung = Sitzung(z => z.Contains("haengt") ? [] : [Erfolg]);

            var laufend = sitzung.ErzeugeAsync(Auftrag("haengt"), abbruch.Token);
            await abbruch.CancelAsync();
            await Assert.ThrowsAsync<OperationCanceledException>(() => laufend);

            Assert.AreEqual(Entwurf, await sitzung.ErzeugeAsync(Auftrag(), CancellationToken.None));
            Assert.IsTrue(prozesse.SkipLast(1).All(p => p.Beendet), "Der abgebrochene Prozess laeuft weiter.");
            Assert.IsFalse(prozesse[^1].Beendet);
        }

        [TestMethod]
        public async Task SilenceEndsWithAMessageInsteadOfWaitingForever()
        {
            using var sitzung = Sitzung(_ => [], TimeSpan.FromMilliseconds(100));

            var fehler = await Assert.ThrowsExactlyAsync<KiFehler>(() => sitzung.ErzeugeAsync(Auftrag(), CancellationToken.None));

            StringAssert.Contains(fehler.Message, "nicht geantwortet");
            Assert.IsTrue(prozesse.Single().Beendet);
        }

        [TestMethod]
        [DataRow("""{"type":"result","subtype":"success","is_error":true,"result":"Not logged in · Please run /login"}""", "nicht angemeldet")]
        [DataRow("""{"type":"result","subtype":"success","is_error":true,"result":"You've hit your session limit"}""", "session limit")]
        [DataRow("""{"type":"result","subtype":"success","is_error":false,"result":"Das mache ich nicht."}""", "keinen Entwurf")]
        [DataRow(null, "unknown option")]
        public async Task FailuresSayWhatIsWrong(string? zeile, string erwartet)
        {
            using var sitzung = Sitzung(_ => [zeile]);

            var fehler = await Assert.ThrowsExactlyAsync<KiFehler>(() => sitzung.ErzeugeAsync(Auftrag(), CancellationToken.None));

            StringAssert.Contains(fehler.Message, erwartet);
        }

        [TestMethod]
        public void TheMessageIsOneLineWithTheImagesBeforeTheText()
        {
            var zeile = ClaudeCodeSitzung.Nachricht(Auftrag("a\nb", new KiBild { Name = "x", MediaType = "image/png", Base64 = "AAAA" }));

            Assert.IsFalse(zeile.Contains('\n'));
            using var dokument = JsonDocument.Parse(zeile);
            var inhalt = dokument.RootElement.GetProperty("message").GetProperty("content");
            Assert.AreEqual("AAAA", inhalt[0].GetProperty("source").GetProperty("data").GetString());
            Assert.AreEqual("a\nb", inhalt[1].GetProperty("text").GetString());
        }

        /// <summary>Text aus fremden Seiten geht an Claude Code - es darf damit nichts tun können.</summary>
        [TestMethod]
        public void ItRunsHiddenWithoutToolsKeysOrUserSettings()
        {
            Environment.SetEnvironmentVariable("ANTHROPIC_API_KEY", "sk-probe");
            try
            {
                var angaben = ClaudeCodeProzess.Startangaben("claude.exe", " opus ", Auftrag());
                var argumente = angaben.ArgumentList.ToList();

                Assert.IsTrue(angaben.CreateNoWindow && !angaben.UseShellExecute);
                Assert.AreEqual(string.Empty, argumente[argumente.IndexOf("--tools") + 1]);
                Assert.AreEqual(string.Empty, argumente[argumente.IndexOf("--setting-sources") + 1]);
                CollectionAssert.Contains(argumente, "--strict-mcp-config");
                Assert.AreEqual("opus", argumente[argumente.IndexOf("--model") + 1]);
                Assert.IsFalse(angaben.Environment.ContainsKey("ANTHROPIC_API_KEY"));
                CollectionAssert.DoesNotContain(ClaudeCodeProzess.Startangaben("claude.exe", null, Auftrag()).ArgumentList, "--model");
            }
            finally
            {
                Environment.SetEnvironmentVariable("ANTHROPIC_API_KEY", null);
            }
        }

        /// <summary>M81: im Spiel zählt die Wartezeit - als Umgebungsvariable, weil eine ältere Fassung den Schalter nicht kennt.</summary>
        [TestMethod]
        public void AQuickRequestStartsClaudeCodeWithLessThinking()
        {
            Assert.AreEqual("low", ClaudeCodeProzess.Startangaben("claude.exe", null, Auftrag() with { Zuegig = true }).Environment["CLAUDE_CODE_EFFORT_LEVEL"]);
            Assert.IsFalse(ClaudeCodeProzess.Startangaben("claude.exe", null, Auftrag()).Environment.TryGetValue("CLAUDE_CODE_EFFORT_LEVEL", out var sonst) && sonst == "low");
        }

        [TestMethod]
        public void TheSearchTakesTheExeBehindNpmAndNeverReplacesAGivenPath()
        {
            var npm = Path.Combine("appdata", "npm", "node_modules", "@anthropic-ai", "claude-code", "bin", "claude.exe");
            string? Finde(string? vorgabe) => ClaudeCodeSuche.Finde(vorgabe, ["", "irgendwo"], "profil", "appdata", "local", p => p == npm);

            Assert.AreEqual(npm, Finde(null));
            Assert.AreEqual(npm, Finde($"\"{npm}\""));
            Assert.IsNull(Finde("weg.exe"));
        }

        /// <summary>Antwortet je Eingabezeile mit den Zeilen aus <c>antwort</c>; <c>null</c> darin heißt: Ende des Prozesses.</summary>
        private sealed class Prozess(Func<string, string?[]> antwort) : TextReader, IClaudeCodeProzess
        {
            private readonly Channel<string?> ausgabe = Channel.CreateUnbounded<string?>();

            public List<string> Gelesen { get; } = [];

            public bool Beendet { get; private set; }

            public TextWriter Eingabe => new Leitung(this);

            public TextReader Ausgabe => this;

            public Task<string> FehlertextAsync() => Task.FromResult("error: unknown option '--json-schema'\n");

            public override async ValueTask<string?> ReadLineAsync(CancellationToken cancellationToken) => await ausgabe.Reader.ReadAsync(cancellationToken);

            protected override void Dispose(bool disposing)
            {
                Beendet = true;
                ausgabe.Writer.TryWrite(null);
            }

            private sealed class Leitung(Prozess prozess) : StringWriter
            {
                public override Task WriteAsync(string? value)
                {
                    prozess.Gelesen.Add(value!);
                    foreach (var zeile in prozess.Antworte(value!))
                        prozess.ausgabe.Writer.TryWrite(zeile);
                    return Task.CompletedTask;
                }
            }

            private string?[] Antworte(string zeile) => antwort(zeile);
        }
    }
}
