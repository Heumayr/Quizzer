using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Logic.Ki;
using Quizzer.Server.Ki;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Quizzer.Server.Tests
{
    /// <summary>
    /// AP19: was <see cref="ClaudeModell"/> wirklich verschickt und wie es die Antwort liest - gegen eine Attrappe auf
    /// 127.0.0.1. Hält eine neue Fassung des Anthropic-Pakets fest: baut sie eine andere Anfrage, fällt das hier.
    /// </summary>
    [TestClass]
    public sealed class ClaudeModellTests
    {
        private static KiAuftrag Auftrag(params KiBild[] bilder) => new("Du entwirfst Fragen.", "Thema: Vulkane", bilder, KiAuftragsbau.Schema());

        private static ClaudeModell Modell(ClaudeAttrappe attrappe) => new("sk-ant-test", "claude-opus-5-6", attrappe.Adresse);

        [TestMethod]
        public async Task TheRequestCarriesKeyModelSchemaImageAndText()
        {
            using var attrappe = new ClaudeAttrappe(200, Antwort("end_turn", "{\"entwuerfe\":", "[]}"));

            var text = await Modell(attrappe).ErzeugeAsync(Auftrag(new KiBild { Name = "a.png", MediaType = "image/png", Base64 = "AAAA" }), CancellationToken.None);

            Assert.AreEqual("{\"entwuerfe\":[]}", text, "Mehrere Textblöcke gehören zusammen, Denkblöcke nicht dazu.");

            var anfrage = attrappe.Anfragen.Single();
            Assert.AreEqual("POST", anfrage.Methode);
            Assert.AreEqual("/v1/messages", anfrage.Pfad);
            Assert.AreEqual("Bearer sk-ant-test", anfrage.Ausweis, "So verschickt das Paket den API-Schlüssel (ClientOptions.ApiKey).");
            Assert.IsFalse(string.IsNullOrEmpty(anfrage.Version), "Ohne anthropic-version weist der Dienst jede Anfrage ab.");

            using var dokument = JsonDocument.Parse(anfrage.Inhalt);
            var wurzel = dokument.RootElement;
            Assert.AreEqual("claude-opus-5-6", wurzel.GetProperty("model").GetString());
            Assert.AreEqual(16000, wurzel.GetProperty("max_tokens").GetInt32());

            var system = wurzel.GetProperty("system")[0];
            Assert.AreEqual("Du entwirfst Fragen.", system.GetProperty("text").GetString());
            Assert.AreEqual("ephemeral", system.GetProperty("cache_control").GetProperty("type").GetString());

            var format = wurzel.GetProperty("output_config").GetProperty("format");
            Assert.AreEqual("json_schema", format.GetProperty("type").GetString());
            Assert.IsTrue(JsonElement.DeepEquals(KiAuftragsbau.Schema(), format.GetProperty("schema")), "Das Schema kommt nicht unverändert an.");

            var nachricht = wurzel.GetProperty("messages").EnumerateArray().Single();
            Assert.AreEqual("user", nachricht.GetProperty("role").GetString());

            var inhalt = nachricht.GetProperty("content").EnumerateArray().ToList();
            CollectionAssert.AreEqual(new[] { "image", "text" }, inhalt.Select(i => i.GetProperty("type").GetString()).ToArray());
            var quelle = inhalt[0].GetProperty("source");
            Assert.AreEqual("base64", quelle.GetProperty("type").GetString());
            Assert.AreEqual("image/png", quelle.GetProperty("media_type").GetString());
            Assert.AreEqual("AAAA", quelle.GetProperty("data").GetString());
            Assert.AreEqual("Thema: Vulkane", inhalt[1].GetProperty("text").GetString());
        }

        /// <summary>Beides hat Rechenzeit gekostet und zählt deshalb auf das Tageslimit.</summary>
        [TestMethod]
        [DataRow("refusal", "abgelehnt")]
        [DataRow("max_tokens", "abgeschnitten")]
        public async Task AnUnusableAnswerIsAnErrorThatCounts(string grund, string meldung)
        {
            using var attrappe = new ClaudeAttrappe(200, Antwort(grund, "{"));

            var fehler = await Assert.ThrowsExactlyAsync<KiFehler>(() => Modell(attrappe).ErzeugeAsync(Auftrag(), CancellationToken.None));

            StringAssert.Contains(fehler.Message, meldung);
            Assert.IsFalse(fehler.Erstatten);
        }

        [TestMethod]
        [DataRow(429, "rate_limit_error", "Ratenlimit")]
        [DataRow(401, "authentication_error", "abgewiesen")]
        public async Task ARefusedRequestIsReportedAndRefunded(int status, string art, string meldung)
        {
            using var attrappe = new ClaudeAttrappe(status, JsonSerializer.Serialize(new { type = "error", error = new { type = art, message = "nein" } }));

            var fehler = await Assert.ThrowsExactlyAsync<KiFehler>(() => Modell(attrappe).ErzeugeAsync(Auftrag(), CancellationToken.None));

            StringAssert.Contains(fehler.Message, meldung);
            Assert.IsTrue(fehler.Erstatten, "Ohne Antwort ist nichts verbraucht.");
        }

        /// <summary>M81: im Spiel zählt die Wartezeit. Ein Modell, das die Vorgabe nicht kennt, soll trotzdem antworten.</summary>
        [TestMethod]
        public async Task AQuickRequestAsksForLessThinkingAndGivesThatUpIfRefused()
        {
            using var attrappe = new ClaudeAttrappe(400, JsonSerializer.Serialize(new { type = "error", error = new { type = "invalid_request_error", message = "effort" } }));

            await Assert.ThrowsExactlyAsync<KiFehler>(() => Modell(attrappe).ErzeugeAsync(Auftrag() with { Zuegig = true }, CancellationToken.None));
            CollectionAssert.AreEqual(new[] { "low", null }, attrappe.Anfragen.Select(Aufwand).ToArray());

            attrappe.Anfragen.Clear();
            await Assert.ThrowsExactlyAsync<KiFehler>(() => Modell(attrappe).ErzeugeAsync(Auftrag(), CancellationToken.None));
            CollectionAssert.AreEqual(new string?[] { null }, attrappe.Anfragen.Select(Aufwand).ToArray(), "Alles andere denkt so lange, wie das Modell es vorsieht.");
        }

        private static string? Aufwand(Anfrage anfrage)
        {
            using var dokument = JsonDocument.Parse(anfrage.Inhalt);
            return dokument.RootElement.GetProperty("output_config").TryGetProperty("effort", out var wert) ? wert.GetString() : null;
        }

        private static string Antwort(string grund, params string[] texte) => JsonSerializer.Serialize(new
        {
            id = "msg_1",
            type = "message",
            role = "assistant",
            model = "claude-opus-5-6",
            content = texte.Select(t => (object)new { type = "text", text = t })
                .Prepend(new { type = "thinking", thinking = "Ich denke nach.", signature = "x" }),
            stop_reason = grund,
            stop_sequence = (string?)null,
            usage = new { input_tokens = 1, output_tokens = 1 },
        });

        private sealed record Anfrage(string Methode, string Pfad, string? Ausweis, string? Version, string Inhalt);

        /// <summary>Antwortet auf jede Anfrage gleich und hebt sie auf. Das Paket bringt seinen eigenen HttpClient mit.</summary>
        private sealed class ClaudeAttrappe : IDisposable
        {
            private readonly HttpListener listener = new();

            public string Adresse { get; }

            public List<Anfrage> Anfragen { get; } = [];

            public ClaudeAttrappe(int status, string antwort)
            {
                var probe = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
                probe.Start();
                Adresse = $"http://127.0.0.1:{((IPEndPoint)probe.LocalEndpoint).Port}";
                probe.Stop();

                listener.Prefixes.Add(Adresse + "/");
                listener.Start();
                _ = Task.Run(() => BedieneAsync(status, Encoding.UTF8.GetBytes(antwort)));
            }

            private async Task BedieneAsync(int status, byte[] antwort)
            {
                while (listener.IsListening)
                {
                    try
                    {
                        var ctx = await listener.GetContextAsync();
                        using var leser = new StreamReader(ctx.Request.InputStream, Encoding.UTF8);
                        Anfragen.Add(new Anfrage(ctx.Request.HttpMethod, ctx.Request.Url!.AbsolutePath,
                            ctx.Request.Headers["Authorization"], ctx.Request.Headers["anthropic-version"], await leser.ReadToEndAsync()));

                        ctx.Response.StatusCode = status;
                        ctx.Response.ContentType = "application/json";
                        await ctx.Response.OutputStream.WriteAsync(antwort);
                        ctx.Response.Close();
                    }
                    catch (Exception) when (!listener.IsListening)
                    {
                        return;
                    }
                }
            }

            public void Dispose() => listener.Close();
        }
    }
}
