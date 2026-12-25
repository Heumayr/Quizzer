using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Transfer.Server;
using Quizzer.DataModels.Transfer.Sync;
using Quizzer.Logic.Sync;
using System.Text.Json;

namespace Quizzer.Client
{
    public sealed record PullResult(int Changed, int Deleted, int MediaDownloaded, IReadOnlyList<string> MediaProblems);

    public sealed record PushResult(int Accepted, int Deleted, IReadOnlyList<SyncRejected> Rejected, int MediaUploaded, IReadOnlyList<string> MediaProblems)
    {
        public static readonly PushResult Nothing = new(0, 0, [], 0, []);

        public bool HadChanges => Accepted + Deleted + Rejected.Count > 0;
    }

    /// <summary>Eine Aenderung, die der Server abgewiesen hat und die deshalb lokal liegen bleibt.</summary>
    /// <param name="Bezeichnung">Wie der Eintrag lokal heisst - leer, wenn er lokal geloescht ist.</param>
    /// <param name="Loeschung">Die abgewiesene Aenderung war das Loeschen.</param>
    /// <param name="ErstAnlage">Dieser Rechner hat die Zeile nie vom Server gehabt - ein Konflikt heisst dann: schon angelegt (V12).</param>
    public sealed record OpenRejection(string Type, Guid Id, SyncRejectReason? Reason, string Message, string Bezeichnung, bool Loeschung, bool ErstAnlage = false);

    /// <summary>
    /// Der Abgleich auf Seite des WPF (M9: „vorerst sollen alle daten zu beginn geladen werden
    /// damit es ganz lokal laufen kann und nur sicherungen spielstaende zurueckgeschickt werden").
    /// <list type="bullet">
    /// <item><see cref="PullAsync"/>: alles, was das Konto sehen darf, in die lokale Datenbank -
    /// danach arbeitet das Programm genau wie ohne Server.</item>
    /// <item><see cref="PushAsync"/>: was sich lokal seit dem letzten Abgleich geaendert hat,
    /// zurueck an den Server. Laeuft im Hintergrund nach jedem Speichern.</item>
    /// </list>
    /// Abholen und Zurueckschicken laufen nie gleichzeitig.
    /// </summary>
    public sealed partial class ClientSyncService(
        QuizzerApiClient api,
        Func<SyncStore> openStore,
        ISyncStateStore stateStore,
        string? mediaRoot)
    {
        private readonly SemaphoreSlim gate = new(1, 1);

        public QuizzerApiClient Api => api;

        /// <summary>Ob der Server beim letzten Abholen schon einmal zurueckgesetzt war (M68) - dann legt nichts von selbst Daten an.</summary>
        public bool ServerWasReset => LoadState().DataEpoch.Length > 0;

        /// <summary>
        /// Holt den vollstaendigen Stand und spielt ihn lokal ein. <b>Vorher wird zurueckgeschickt</b>,
        /// was lokal noch offen ist - sonst ueberschriebe das Abholen eigene Aenderungen.
        /// </summary>
        public Task<PullResult> PullAsync(CancellationToken ct = default) => PullCoreAsync(null, ct);

        private async Task<PullResult> PullCoreAsync(MassDeletion? approved, CancellationToken ct)
        {
            await gate.WaitAsync(ct);
            try
            {
                var state = LoadState();

                if (state.Manifest.Count > 0)
                {
                    try
                    {
                        await PushCoreAsync(state, approved, ct);
                    }
                    catch (DataResetException)
                    {
                        // M68: Offenes stammt von vor dem Zuruecksetzen und darf nicht zurueck an den Server. Das Abholen
                        // unten nimmt lokal weg, was dort fehlt.
                    }
                }

                var snapshot = await GetSnapshotAsync(ct);

                int changed, deleted;
                await using (var store = openStore())
                {
                    var local = (await store.ReadAllAsync(ct)).ToDictionary(r => r.Key);
                    var remote = snapshot.Rows.ToDictionary(r => r.Key);

                    var upserts = snapshot.Rows.Where(r => !local.TryGetValue(r.Key, out var l) || l.Hash != r.Hash).ToList();

                    // Zweite Linie hinter dem Server: ein Dateifeld mit Pfad statt Namen wird
                    // geleert, bevor es lokal landet - sonst oeffnete das Anzeigen eine Verbindung
                    // zu einem fremden Rechner (SyncDateifelder).
                    foreach (var row in upserts)
                        SyncDateifelder.Entschaerfe(row);

                    // Lokal vorhanden, am Server nicht (mehr) sichtbar. Eine Frage, die am Server nur
                    // den Typ gewechselt hat, ist kein Loeschfall - die Umwandlung erledigt ApplyAsync.
                    var remoteIds = remote.Keys.Select(k => k.Id).ToHashSet();
                    var deletes = local.Keys.Where(k => !remote.ContainsKey(k) && !remoteIds.Contains(k.Id)).ToList();

                    await store.ApplyAsync(upserts, deletes, strict: false, cancellationToken: ct);
                    changed = upserts.Count;
                    deleted = deletes.Count;
                }

                state.Manifest = snapshot.Rows.ToDictionary(r => r.Key, r => r.Hash);
                state.Suppressed.Clear();
                state.Rejections.Clear();
                state.DataEpoch = snapshot.DataEpoch ?? string.Empty;
                state.LastPullAt = DateTimeOffset.UtcNow;
                stateStore.Save(state);

                var (downloaded, problems) = await DownloadMediaAsync(ct);
                return new PullResult(changed, deleted, downloaded, problems);
            }
            finally
            {
                gate.Release();
            }
        }

        /// <summary>Schickt die lokalen Aenderungen zurueck. Ohne Aenderungen geht nichts uebers Netz.</summary>
        public async Task<PushResult> PushAsync(CancellationToken ct = default)
        {
            await gate.WaitAsync(ct);
            try
            {
                var state = LoadState();
                return await PushCoreAsync(state, null, ct);
            }
            finally
            {
                gate.Release();
            }
        }

        /// <summary>
        /// Wie viele abgewiesene Aenderungen lokal liegen. 0 auch, wenn niemand angemeldet ist -
        /// das fragt die Statuszeile, und die soll dabei nicht werfen.
        /// </summary>
        public int CountRejections()
            => api.Account == null ? 0 : LoadState().Suppressed.Count;

        /// <summary>
        /// Die abgewiesenen Aenderungen mit Grund und lokaler Bezeichnung - fuer „Warum?".
        /// </summary>
        public async Task<IReadOnlyList<OpenRejection>> GetRejectionsAsync(CancellationToken ct = default)
        {
            var state = LoadState();

            if (state.Suppressed.Count == 0)
                return [];

            Dictionary<SyncKey, SyncRow> local;
            await using (var store = openStore())
                local = (await store.ReadAllAsync(ct)).ToDictionary(r => r.Key);

            // Ueber die Id, nicht den Schluessel: nach einem Typwechsel der Frage steht sie unter dem alten Typ.
            var vomServer = state.Manifest.Keys.Select(k => k.Id).ToHashSet();

            return state.Suppressed
                .Select(s =>
                {
                    state.Rejections.TryGetValue(s.Key, out var warum);
                    local.TryGetValue(s.Key, out var row);

                    return new OpenRejection(
                        s.Key.Type, s.Key.Id, warum?.Reason,
                        warum?.Message ?? "Der Grund wurde nicht gespeichert (Ablehnung von vor 2026-10-22).",
                        row == null ? string.Empty : Bezeichnung(row),
                        s.Value == DeletedMarker,
                        s.Value != DeletedMarker && !vomServer.Contains(s.Key.Id));
                })
                .OrderBy(r => r.Type).ThenBy(r => r.Bezeichnung)
                .ToList();
        }

        /// <summary>
        /// Schickt die abgewiesenen Aenderungen noch einmal - etwa wenn ein Verweis inzwischen
        /// am Server angekommen ist oder der Admin ein Recht vergeben hat. Was wieder abgewiesen
        /// wird, liegt danach wieder hier.
        /// </summary>
        public async Task<PushResult> ResendRejectedAsync(CancellationToken ct = default)
        {
            await gate.WaitAsync(ct);
            try
            {
                var state = LoadState();
                state.Suppressed.Clear();
                state.Rejections.Clear();
                return await PushCoreAsync(state, null, ct);
            }
            finally
            {
                gate.Release();
            }
        }

        private static readonly string[] BezeichnungsFelder = ["Designation", "StepText", "Name", "UserName", "Text"];

        private static string Bezeichnung(SyncRow row)
        {
            foreach (var feld in BezeichnungsFelder)
            {
                if (GetString(row, feld) is { Length: > 0 } text)
                    return text.Length > 80 ? text[..79] + "…" : text;
            }

            return string.Empty;
        }

        /// <summary>Ob es lokal etwas gibt, das der Server noch nicht hat.</summary>
        public async Task<int> CountPendingAsync(CancellationToken ct = default)
        {
            var state = LoadState();
            var request = await BuildRequestAsync(state, ct);
            return request.Upserts.Count + request.Deletes.Count;
        }

        private async Task<SyncPushRequest> BuildRequestAsync(SyncState state, CancellationToken ct)
        {
            List<SyncRow> local;
            await using (var store = openStore())
                local = await store.ReadAllAsync(ct);

            var request = SyncDiff.Compute(local, state.Manifest);
            request.DataEpoch = state.DataEpoch;

            // Was der Server abgewiesen hat, geht erst wieder mit, wenn es sich lokal erneut aendert.
            request.Upserts.RemoveAll(u => state.Suppressed.TryGetValue(u.Row.Key, out var hash) && hash == u.Row.Hash);
            request.Deletes.RemoveAll(d => state.Suppressed.TryGetValue(d.Key, out var hash) && hash == DeletedMarker);

            return request;
        }

        private const string DeletedMarker = "(gelöscht)";

        private async Task<PushResult> PushCoreAsync(SyncState state, MassDeletion? approved, CancellationToken ct)
        {
            var request = await BuildRequestAsync(state, ct);

            if (request.Upserts.Count == 0 && request.Deletes.Count == 0)
                return PushResult.Nothing;

            GuardMassDelete(request, state, approved);

            SyncPushResponse response;
            try
            {
                response = await api.PushAsync(request, ct);
            }
            catch (ApiException ex) when (ex.StatusCode == System.Net.HttpStatusCode.Conflict)
            {
                // Der Server konnte die Zeilen als Ganzes nicht speichern (etwa ein Verweis auf eine
                // inzwischen geloeschte Zeile). Dann einzeln: was geht, geht hinein, was nicht geht,
                // wird zurueckgestellt - sonst scheiterte derselbe Stapel bei jedem Versuch, und auch
                // das Abholen bliebe blockiert (Durchsicht 2026-10-21, Fund 4).
                response = await Kategorienachschub.PushAsync(api, request, await ReadLocalAsync(ct), ct)
                    ?? await PushOneByOneAsync(request, ex.Message, ct);
            }

            // Erst die Zeilen, dann ihre Medien - und nur die der angenommenen Zeilen. Der Server
            // nimmt eine Datei nur noch an, wenn eine Zeile sie verwendet, die das Konto schreiben
            // darf (Sicherheitspruefung 2026-10-21); vorher konnte jedes Konto beliebig viele
            // Dateien ablegen, die dann jeder Client herunterlud.
            var angenommen = response.Accepted.Select(a => new SyncKey(a.Type, a.Id)).ToHashSet();
            var (uploaded, mediaProblems) = await UploadMediaAsync(
                request.Upserts.Select(u => u.Row).Where(r => angenommen.Contains(r.Key)), ct);

            foreach (var accepted in response.Accepted)
            {
                var key = new SyncKey(accepted.Type, accepted.Id);

                // Eine Frage mit neuem Typ steht unter einem neuen Schluessel; der alte faellt weg.
                foreach (var stale in state.Manifest.Keys.Where(k => k.Id == key.Id && k != key).ToList())
                    state.Manifest.Remove(stale);

                state.Manifest[key] = accepted.Hash;
                state.Suppressed.Remove(key);
                state.Rejections.Remove(key);
            }

            foreach (var deleted in response.Deleted)
            {
                state.Manifest.Remove(deleted);
                state.Suppressed.Remove(deleted);
                state.Rejections.Remove(deleted);
            }

            foreach (var rejected in response.Rejected)
            {
                var key = new SyncKey(rejected.Type, rejected.Id);
                var upsert = request.Upserts.FirstOrDefault(u => u.Row.Key == key);
                state.Suppressed[key] = upsert?.Row.Hash ?? DeletedMarker;
                state.Rejections[key] = rejected;
            }

            state.LastPushAt = DateTimeOffset.UtcNow;
            stateStore.Save(state);

            return new PushResult(response.Accepted.Count, response.Deleted.Count, response.Rejected, uploaded, mediaProblems);
        }

        private async Task<List<SyncRow>> ReadLocalAsync(CancellationToken ct)
        {
            await using var store = openStore();
            return await store.ReadAllAsync(ct);
        }

        private async Task<SyncPushResponse> PushOneByOneAsync(SyncPushRequest request, string reason, CancellationToken ct)
        {
            var total = new SyncPushResponse();

            // Loeschungen zuerst und von unten nach oben, Zeilen von oben nach unten - dieselbe
            // Reihenfolge, die der Server selbst verwendet.
            var singles = request.Deletes
                .OrderByDescending(d => SyncModel.TryGet(d.Type, out var e) ? e.Rank : 0)
                .Select(d => new SyncPushRequest { DataEpoch = request.DataEpoch, Deletes = [d] })
                .Concat(request.Upserts
                    .OrderBy(u => SyncModel.TryGet(u.Row.Type, out var e) ? e.Rank : 0)
                    .Select(u => new SyncPushRequest { DataEpoch = request.DataEpoch, Upserts = [u] }));

            foreach (var single in singles)
            {
                try
                {
                    var part = await api.PushAsync(single, ct);
                    total.Accepted.AddRange(part.Accepted);
                    total.Deleted.AddRange(part.Deleted);
                    total.Rejected.AddRange(part.Rejected);
                }
                catch (ApiException ex) when (ex.StatusCode == System.Net.HttpStatusCode.Conflict)
                {
                    var key = single.Deletes.Count > 0 ? single.Deletes[0].Key : single.Upserts[0].Row.Key;
                    total.Rejected.Add(new SyncRejected
                    {
                        Type = key.Type,
                        Id = key.Id,
                        Reason = SyncRejectReason.Invalid,
                        Message = string.IsNullOrWhiteSpace(ex.Message) ? reason : ex.Message,
                    });
                }
            }

            // Ein später gelöschtes Spiel nimmt mit, was einzeln abgewiesen wurde - keine Zeile zugleich abgewiesen und gelöscht (P5-1, wie R1-4).
            total.Rejected.RemoveAll(r => total.Deleted.Contains(new SyncKey(r.Type, r.Id)));
            return total;
        }

        private SyncState LoadState()
        {
            var accountId = api.Account?.AccountId ?? throw new InvalidOperationException("Nicht angemeldet.");
            var state = stateStore.Load();

            // Ein Zustand eines anderen Kontos gilt hier nicht - dann wird alles neu verglichen.
            return state != null && state.AccountId == accountId ? state : new SyncState { AccountId = accountId };
        }

        private async Task<(int Count, List<string> Problems)> DownloadMediaAsync(CancellationToken ct)
        {
            var problems = new List<string>();

            if (string.IsNullOrWhiteSpace(mediaRoot))
                return (0, problems);

            var count = 0;

            foreach (var file in await api.GetMediaManifestAsync(ct))
            {
                if (!MediaPaths.TryNormalize(file.Path, out var normalized))
                    continue;

                var full = MediaPaths.ToFullPath(mediaRoot, normalized);
                if (full == null)
                    continue;

                if (File.Exists(full))
                {
                    // Nie ueberschreiben: eine gleichnamige lokale Datei ist eine eigene.
                    if (new FileInfo(full).Length != file.Size)
                        problems.Add($"{normalized}: liegt lokal schon mit anderem Inhalt, nicht ersetzt.");
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(full)!);
                var temp = full + ".download";

                await using (var output = File.Create(temp))
                {
                    if (!await api.DownloadMediaAsync(normalized, output, ct))
                    {
                        problems.Add($"{normalized}: vom Server nicht herausgegeben.");
                        continue;
                    }
                }

                File.Move(temp, full);
                count++;
            }

            return (count, problems);
        }

        private async Task<(int Count, List<string> Problems)> UploadMediaAsync(IEnumerable<SyncRow> rows, CancellationToken ct)
        {
            var problems = new List<string>();

            if (string.IsNullOrWhiteSpace(mediaRoot))
                return (0, problems);

            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var row in rows)
            {
                switch (row.Type)
                {
                    case nameof(QuestionStepResource):
                        AddIfSet(paths, row, nameof(QuestionStepResource.ResourceFileName), MediaPaths.ForResource);
                        break;
                    case nameof(LocationQuestion):
                    case nameof(RevealQuestion):
                        AddIfSet(paths, row, nameof(RevealQuestion.ImageFileName), MediaPaths.ForResource);
                        break;
                    case nameof(Player):
                        AddIfSet(paths, row, nameof(Player.UserPictureFileName), name => name);
                        break;
                    case nameof(GameTheme):
                        if (GetString(row, nameof(GameTheme.FolderName)) is { Length: > 0 } folder)
                        {
                            var directory = Path.Combine(mediaRoot, MediaPaths.ThemesFolder, folder);
                            if (Directory.Exists(directory))
                            {
                                foreach (var file in Directory.EnumerateFiles(directory))
                                    paths.Add(MediaPaths.ForTheme(folder, Path.GetFileName(file)));
                            }
                        }
                        break;
                }
            }

            var count = 0;

            foreach (var path in paths)
            {
                if (!MediaPaths.TryNormalize(path, out var normalized))
                    continue;

                var full = MediaPaths.ToFullPath(mediaRoot, normalized);
                if (full == null || !File.Exists(full))
                    continue;

                try
                {
                    if (await api.UploadMediaAsync(normalized, () => File.OpenRead(full), ct))
                        count++;
                    else
                        problems.Add($"{normalized}: am Server liegt unter diesem Namen schon eine andere Datei.");
                }
                catch (ApiException ex)
                {
                    // Eine Datei, die der Server nicht nimmt (zu gross, falsche Endung), darf den
                    // Abgleich der Zeilen nicht aufhalten (Durchsicht 2026-10-21, Fund 3).
                    problems.Add($"{normalized}: vom Server abgewiesen ({ex.Message}).");
                }
            }

            return (count, problems);
        }

        private static void AddIfSet(HashSet<string> paths, SyncRow row, string field, Func<string, string> toPath)
        {
            if (GetString(row, field) is { Length: > 0 } name)
                paths.Add(toPath(name));
        }

        private static string? GetString(SyncRow row, string field)
            => row.Values.TryGetValue(field, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }
}
