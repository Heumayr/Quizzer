using Microsoft.EntityFrameworkCore;
using Quizzer.Logic.Context;

namespace Quizzer.Server.Sync
{
    /// <summary>
    /// Haelt Push und Zuruecksetzen auseinander (M68): Pushes laufen nebeneinander, das Zuruecksetzen allein. Sonst
    /// schriebe ein Push, der den Datenstand schon geprueft hat, seine Zeilen in die eben geleerte Datenbank.
    /// Im Speicher genuegt: es laeuft genau ein Server je Datenbank.
    /// </summary>
    public sealed class DataEpochGate
    {
        private const int MaxPushes = 64;

        private readonly SemaphoreSlim places = new(MaxPushes, MaxPushes);
        private readonly SemaphoreSlim single = new(1, 1);

        public async Task<IDisposable> EnterPushAsync(CancellationToken ct)
        {
            await places.WaitAsync(ct);
            return new Release(() => places.Release());
        }

        /// <summary>Wartet laufende Pushes ab und haelt neue auf.</summary>
        public async Task<IDisposable> EnterResetAsync(CancellationToken ct)
        {
            await single.WaitAsync(ct);
            var taken = 0;

            try
            {
                for (; taken < MaxPushes; taken++)
                    await places.WaitAsync(ct);
            }
            catch
            {
                if (taken > 0)
                    places.Release(taken);

                single.Release();
                throw;
            }

            return new Release(() =>
            {
                places.Release(MaxPushes);
                single.Release();
            });
        }

        /// <summary>Der Datenstand; leer, solange nie zurueckgesetzt wurde.</summary>
        internal static async Task<string> CurrentAsync(DataContext context, CancellationToken ct)
            => await context.ServerDataStates.AsNoTracking().Select(s => s.DataEpoch).FirstOrDefaultAsync(ct) ?? string.Empty;

        private sealed class Release(Action release) : IDisposable
        {
            private Action? release = release;

            public void Dispose() => Interlocked.Exchange(ref release, null)?.Invoke();
        }
    }
}
