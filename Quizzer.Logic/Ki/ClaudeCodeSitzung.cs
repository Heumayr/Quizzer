using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Quizzer.Logic.Ki
{
    /// <summary>
    /// Fragenentwürfe über Claude Code auf diesem Rechner (M71): ohne API-Schlüssel, mit der Anmeldung, die dort
    /// hinterlegt ist. Die erste Anfrage startet Claude Code unsichtbar im Hintergrund, jede weitere geht in dieselbe
    /// Sitzung - sie kennt damit die schon entworfenen Fragen.
    /// <para>
    /// Neu gestartet wird nach <see cref="MaxAuftraege"/> Anfragen (der Verlauf geht jedes Mal mit), nach
    /// <see cref="Ruhezeit"/> ohne Anfrage, nach Abbruch, nach jedem Fehler und wenn ein Auftrag einen anderen Systemtext oder
    /// ein anderes Schema hat (M81) - beides nimmt Claude Code nur beim Start.
    /// </para>
    /// </summary>
    public sealed class ClaudeCodeSitzung : IKiModell, IDisposable
    {
        public const int MaxAuftraege = 10;

        private readonly Func<KiAuftrag, IClaudeCodeProzess> starte;
        private readonly TimeSpan frist;
        private readonly SemaphoreSlim tor = new(1, 1);
        private readonly Timer ruhe;

        private IClaudeCodeProzess? prozess;
        private int auftraege;
        private (string System, string Schema) gestartetMit;
        private volatile bool beendet;

        public static TimeSpan Ruhezeit { get; } = TimeSpan.FromMinutes(10);

        public ClaudeCodeSitzung(string programm, string? modell)
            : this(auftrag => ClaudeCodeProzess.Starte(programm, modell, auftrag), TimeSpan.FromMinutes(6))
        {
        }

        internal ClaudeCodeSitzung(Func<KiAuftrag, IClaudeCodeProzess> starte, TimeSpan frist)
        {
            this.starte = starte;
            this.frist = frist;
            ruhe = new Timer(_ => BeendeWennFrei());
        }

        /// <remarks>Über <see cref="Task.Run(Func{Task})"/>: Start und Schreiben in die Leitung blockieren, der Aufrufer ist die Oberfläche.</remarks>
        public Task<string> ErzeugeAsync(KiAuftrag auftrag, CancellationToken ct) => Task.Run(() => FrageAsync(auftrag, ct), ct);

        private async Task<string> FrageAsync(KiAuftrag auftrag, CancellationToken ct)
        {
            await tor.WaitAsync(ct);

            try
            {
                using var ende = CancellationTokenSource.CreateLinkedTokenSource(ct);
                ende.CancelAfter(frist);

                try
                {
                    return await FrageProzessAsync(auftrag, ende.Token);
                }
                catch (Exception e)
                {
                    // Was halb gelesen ist, gehörte sonst zur nächsten Anfrage.
                    BeendeProzess();

                    if (e is OperationCanceledException && !ct.IsCancellationRequested)
                        throw new KiFehler($"Claude Code hat nach {frist.TotalMinutes:0} Minuten nicht geantwortet.");

                    if (e is IOException or Win32Exception)
                        throw new KiFehler($"Claude Code ließ sich nicht benutzen: {e.Message}");

                    throw;
                }
            }
            finally
            {
                if (!beendet)
                    ruhe.Change(Ruhezeit, Timeout.InfiniteTimeSpan);

                tor.Release();
            }
        }

        private async Task<string> FrageProzessAsync(KiAuftrag auftrag, CancellationToken ct)
        {
            ObjectDisposedException.ThrowIf(beendet, this);

            var vorgabe = (auftrag.System, auftrag.Schema.GetRawText());

            if (auftraege >= MaxAuftraege || gestartetMit != vorgabe)
                BeendeProzess();

            var p = prozess;
            if (p == null)
            {
                prozess = p = starte(auftrag);
                gestartetMit = vorgabe;
                auftraege = 0;
            }

            auftraege++;

            // WaitAsync statt des Tokens im Aufruf: unter Windows bricht ein Token eine wartende Prozessleitung nicht ab.
            await p.Eingabe.WriteAsync(Nachricht(auftrag) + "\n").WaitAsync(ct);
            await p.Eingabe.FlushAsync(CancellationToken.None).WaitAsync(ct);

            while (await p.Ausgabe.ReadLineAsync(CancellationToken.None).AsTask().WaitAsync(ct) is { } zeile)
            {
                if (LiesErgebnis(zeile) is { } json)
                    return json;
            }

            throw new KiFehler(Kurz(await p.FehlertextAsync().WaitAsync(ct)) is { Length: > 0 } grund
                ? $"Claude Code hat sich beendet: {grund}"
                : "Claude Code hat sich beendet, ohne zu antworten.");
        }

        /// <summary>Eine Zeile für <c>--input-format stream-json</c>, Bilder als Base64-Blöcke vor dem Text.</summary>
        internal static string Nachricht(KiAuftrag auftrag)
        {
            var inhalt = new JsonArray();

            foreach (var bild in auftrag.Bilder)
            {
                inhalt.Add(new JsonObject
                {
                    ["type"] = "image",
                    ["source"] = new JsonObject { ["type"] = "base64", ["media_type"] = bild.MediaType, ["data"] = bild.Base64 },
                });
            }

            inhalt.Add(new JsonObject { ["type"] = "text", ["text"] = auftrag.Nutzer });

            return new JsonObject
            {
                ["type"] = "user",
                ["message"] = new JsonObject { ["role"] = "user", ["content"] = inhalt },
            }.ToJsonString();
        }

        /// <summary>Der Entwurf aus der Abschlusszeile; <c>null</c> bei jeder anderen Zeile (Verlauf, Status, Hinweistext).</summary>
        internal static string? LiesErgebnis(string zeile)
        {
            if (!zeile.StartsWith('{'))
                return null;

            using var dokument = JsonDocument.Parse(zeile);
            var wurzel = dokument.RootElement;

            if (Text(wurzel, "type") != "result")
                return null;

            // Ein API-Fehler kommt mit subtype "success" - nur is_error sagt es.
            if (wurzel.TryGetProperty("is_error", out var fehler) && fehler.ValueKind == JsonValueKind.True)
                throw new KiFehler(Meldung(Text(wurzel, "result") ?? Text(wurzel, "subtype") ?? "unbekannter Fehler"));

            if (wurzel.TryGetProperty("structured_output", out var entwurf) && entwurf.ValueKind == JsonValueKind.Object)
                return entwurf.GetRawText();

            throw new KiFehler("Claude hat keinen Entwurf geliefert. Thema oder Material anders formulieren.", erstatten: false);
        }

        private static string Meldung(string grund)
            => grund.Contains("/login", StringComparison.OrdinalIgnoreCase)
                ? "Claude Code ist nicht angemeldet. Unter „KI einrichten“ auf „Anmelden“ klicken und danach noch einmal versuchen."
                : $"Claude Code meldet: {Kurz(grund)}";

        private static string? Text(JsonElement e, string name)
            => e.TryGetProperty(name, out var wert) && wert.ValueKind == JsonValueKind.String ? wert.GetString() : null;

        private static string Kurz(string text) => text.Trim() is { Length: > 300 } lang ? lang[..300] + " …" : text.Trim();

        private void BeendeProzess() => Interlocked.Exchange(ref prozess, null)?.Dispose();

        private void BeendeWennFrei()
        {
            if (!tor.Wait(0))
                return;

            BeendeProzess();
            tor.Release();
        }

        /// <summary>Beendet Claude Code sofort, auch mitten in einer Anfrage.</summary>
        public void Dispose()
        {
            beendet = true;
            ruhe.Dispose();
            BeendeProzess();
        }
    }
}
