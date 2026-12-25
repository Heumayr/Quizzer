using Quizzer.DataModels.Transfer.Sync;
using Quizzer.Logic.Context;

namespace Quizzer.Client
{
    public enum SyncStatus
    {
        /// <summary>Alles beim Server.</summary>
        UpToDate,

        /// <summary>Lokal gespeichert, wird gleich geschickt.</summary>
        Pending,

        /// <summary>Wird gerade geschickt.</summary>
        Pushing,

        /// <summary>Server nicht erreichbar - wird wiederholt, lokal geht nichts verloren.</summary>
        Offline,

        /// <summary>Sitzung abgelaufen - Anmeldung noetig.</summary>
        SignedOut,

        /// <summary>Der Server hat Aenderungen abgewiesen.</summary>
        Rejected,
    }

    /// <param name="Offen">
    /// Wie viele abgewiesene Aenderungen insgesamt lokal liegen - nicht nur die dieses Pushs. Ein
    /// spaeterer Push ohne Ablehnung meldete sonst „Abgeglichen", obwohl sie still liegen blieben.
    /// </param>
    /// <param name="PendingMassDeletion">
    /// Was die Massenlösch-Sperre aufhält (V06) - ein ausdrücklicher Abgleich fragt danach. Der Hintergrund gibt es nie frei.
    /// </param>
    public sealed record SyncStatusInfo(SyncStatus Status, DateTimeOffset? LastSuccess, string Message, IReadOnlyList<SyncRejected> Rejected, int Offen = 0,
        MassDeletion? PendingMassDeletion = null);

    /// <summary>
    /// Schickt Aenderungen nebenher zum Server (M9: „speicherungen werden nebenbei immer an den
    /// server uebermittelt dass der spielstand geladen werden kann").
    /// <list type="bullet">
    /// <item>Haengt an <see cref="DataChangeNotifier.Saved"/> - jedes Speichern, egal wo.</item>
    /// <item>Wartet <see cref="Debounce"/> ab, damit eine Folge von Speichervorgaengen (ein
    /// Spielzug schreibt mehrmals) als ein Push hinausgeht.</item>
    /// <item>Ohne Netz: lokal geht nichts verloren; wiederholt wird mit wachsendem Abstand.</item>
    /// </list>
    /// </summary>
    public sealed class BackgroundSync : IDisposable
    {
        private readonly ClientSyncService sync;
        private readonly object sync_ = new();
        private readonly CancellationTokenSource stop = new();
        private Timer? timer;
        private bool running;
        private bool again;
        private TimeSpan retryDelay;

        public BackgroundSync(ClientSyncService sync, TimeSpan? debounce = null)
        {
            this.sync = sync;
            Debounce = debounce ?? TimeSpan.FromSeconds(3);
            retryDelay = MinRetry;
            Status = new SyncStatusInfo(SyncStatus.UpToDate, null, "Abgeglichen.", []);
        }

        public static readonly TimeSpan MinRetry = TimeSpan.FromSeconds(15);

        public static readonly TimeSpan MaxRetry = TimeSpan.FromMinutes(5);

        public TimeSpan Debounce { get; }

        public SyncStatusInfo Status { get; private set; }

        /// <summary>Wird auf einem Hintergrund-Thread ausgeloest.</summary>
        public event EventHandler<SyncStatusInfo>? StatusChanged;

        public void Start()
        {
            DataChangeNotifier.Saved += OnSaved;
            Schedule(Debounce);
        }

        private void OnSaved(object? sender, EventArgs e)
        {
            if (Status.Status != SyncStatus.Pushing)
                SetStatus(SyncStatus.Pending, "Lokal gespeichert, wird übertragen …");

            Schedule(Debounce);
        }

        private void Schedule(TimeSpan delay)
        {
            lock (sync_)
            {
                if (stop.IsCancellationRequested)
                    return;

                timer ??= new Timer(_ => _ = RunAsync(), null, Timeout.Infinite, Timeout.Infinite);
                timer.Change(delay, Timeout.InfiniteTimeSpan);
            }
        }

        /// <summary>Jetzt sofort schicken und abwarten - etwa vor dem Beenden.</summary>
        public Task FlushAsync() => RunAsync();

        private async Task RunAsync()
        {
            lock (sync_)
            {
                if (running)
                {
                    again = true;
                    return;
                }

                running = true;
            }

            try
            {
                do
                {
                    lock (sync_) again = false;
                    await PushOnceAsync();
                }
                while (Volatile.Read(ref again) && !stop.IsCancellationRequested);
            }
            finally
            {
                lock (sync_) running = false;
            }
        }

        private async Task PushOnceAsync()
        {
            SetStatus(SyncStatus.Pushing, "Wird übertragen …");

            try
            {
                var result = await sync.PushAsync(stop.Token);
                retryDelay = MinRetry;

                var offen = sync.CountRejections();

                if (offen > 0)
                {
                    SetStatus(SyncStatus.Rejected, NichtUebertragen(offen), result.Rejected, success: true, offen: offen);
                }
                else
                {
                    SetStatus(SyncStatus.UpToDate, "Abgeglichen.", success: true);
                }
            }
            catch (SessionExpiredException)
            {
                SetStatus(SyncStatus.SignedOut, "Die Sitzung ist abgelaufen. Lokal ist alles gespeichert; nach dem Anmelden wird übertragen.");
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested)
            {
            }
            catch (SyncSafetyException ex)
            {
                // Kein Wiederholen: derselbe Zustand fuehrte zum selben Ergebnis. Und keine Freigabe - fail-closed (V06).
                SetStatus(SyncStatus.Rejected, ex.Message, massDeletion: ex.MassDeletion);
            }
            catch (DataResetException ex)
            {
                // Kein Wiederholen: erst das Abholen bringt den neuen Datenstand (M70).
                SetStatus(SyncStatus.Rejected, ex.Message);
            }
            catch (Exception ex) when (ex is ServerUnreachableException or IOException)
            {
                SetStatus(SyncStatus.Offline, $"Server nicht erreichbar - lokal ist alles gespeichert. Neuer Versuch in {retryDelay.TotalSeconds:0} s. ({ex.Message})");
                ScheduleRetry();
            }
            catch (ApiException ex)
            {
                // Der Server ist da, hat aber nein gesagt - das ist etwas anderes als „nicht erreichbar".
                SetStatus(SyncStatus.Rejected, $"Der Server hat abgelehnt: {ex.Message} Neuer Versuch in {retryDelay.TotalSeconds:0} s.");
                ScheduleRetry();
            }
            catch (Exception ex)
            {
                // Alles andere (etwa die lokale Datenbank) darf den Abgleich nicht still im Zustand
                // „Wird uebertragen" stehen lassen - der Fehler war bisher nirgends zu sehen
                // (Durchsicht 2026-10-21, Fund 8).
                SetStatus(SyncStatus.Rejected, $"Abgleich gescheitert: {ex.Message} Neuer Versuch in {retryDelay.TotalSeconds:0} s.");
                ScheduleRetry();
            }
        }

        /// <summary>Die Statuszeile bei liegengebliebenen Ablehnungen.</summary>
        public static string NichtUebertragen(int offen)
            => offen == 1
                ? "1 Änderung nicht übertragen - der Server hat sie abgewiesen."
                : $"{offen} Änderungen nicht übertragen - der Server hat sie abgewiesen.";

        /// <summary>
        /// Nach „Erneut senden" oder „Serverstand übernehmen" die Statuszeile neu setzen - beides
        /// laeuft am Hintergrund vorbei direkt ueber den <see cref="ClientSyncService"/>.
        /// </summary>
        public void Refresh()
        {
            var offen = sync.CountRejections();

            if (offen > 0)
                SetStatus(SyncStatus.Rejected, NichtUebertragen(offen), offen: offen, success: true);
            else
                SetStatus(SyncStatus.UpToDate, "Abgeglichen.", success: true);
        }

        private void ScheduleRetry()
        {
            Schedule(retryDelay);
            retryDelay = TimeSpan.FromTicks(Math.Min(retryDelay.Ticks * 2, MaxRetry.Ticks));
        }

        private void SetStatus(SyncStatus status, string message, IReadOnlyList<SyncRejected>? rejected = null, bool success = false, int? offen = null,
            MassDeletion? massDeletion = null)
        {
            // Ohne Angabe bleibt die Zahl stehen: "Wird übertragen …" laesst die Ablehnungen nicht verschwinden.
            Status = new SyncStatusInfo(status, success ? DateTimeOffset.Now : Status.LastSuccess, message, rejected ?? [], offen ?? Status.Offen, massDeletion);
            StatusChanged?.Invoke(this, Status);
        }

        public void Dispose()
        {
            DataChangeNotifier.Saved -= OnSaved;
            stop.Cancel();
            lock (sync_)
            {
                timer?.Dispose();
                timer = null;
            }
            stop.Dispose();
        }
    }
}
