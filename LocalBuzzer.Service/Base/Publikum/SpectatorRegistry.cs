namespace LocalBuzzer.Service.Base.Publikum
{
    /// <summary>Ein verbundener Zuschauer: seine selbst gewaehlte Kennung und die Adresse seines Geraets.</summary>
    public sealed record Spectator(Guid Id, string Address);

    /// <summary>
    /// Die Zuschauer am Buzzer-Server (E07): wer ohne Spielerplatz verbunden ist. Getrennt von
    /// <see cref="PlayerConnectionRegistry"/>, damit eine Zuschauer-Verbindung nie als Spieler gilt.
    /// <para>
    /// Hinein darf jeder im WLAN, ohne Bestaetigung - deshalb die Obergrenzen. Die Kennung denkt sich das Telefon aus; sie
    /// haelt nur seine Stimme beim Wiederverbinden zusammen und ist kein Ausweis.
    /// </para>
    /// </summary>
    public sealed class SpectatorRegistry
    {
        public const int MaxTotal = 100;

        /// <summary>So viele Zuschauer (und Stimmen) je Adresse - im WLAN hat jedes Telefon seine eigene.</summary>
        public const int MaxPerAddress = 4;

        private readonly object gate = new();
        private readonly Dictionary<string, Spectator> byConnection = new();

        public int Count
        {
            get { lock (gate) return byConnection.Count; }
        }

        /// <summary>
        /// Traegt einen Zuschauer ein. War seine Kennung schon verbunden, gewinnt die neue Verbindung, und die alte kommt in
        /// <paramref name="replaced"/> zurueck. <c>false</c>: zu viele.
        /// </summary>
        public bool TryJoin(string connectionId, Spectator spectator, out string? replaced)
        {
            ArgumentNullException.ThrowIfNull(spectator);

            lock (gate)
            {
                replaced = byConnection.FirstOrDefault(e => e.Value.Id == spectator.Id).Key;

                if (replaced == null
                    && (byConnection.Count >= MaxTotal || byConnection.Values.Count(s => s.Address == spectator.Address) >= MaxPerAddress))
                    return false;

                if (replaced != null)
                    byConnection.Remove(replaced);

                byConnection[connectionId] = spectator;
                return true;
            }
        }

        /// <summary><c>false</c>, wenn die Verbindung schon abgeloest war.</summary>
        public bool Leave(string connectionId)
        {
            lock (gate) return byConnection.Remove(connectionId);
        }

        public Spectator? Find(string connectionId)
        {
            lock (gate) return byConnection.GetValueOrDefault(connectionId);
        }

        public IReadOnlyList<(string ConnectionId, Spectator Spectator)> Snapshot()
        {
            lock (gate) return byConnection.Select(e => (e.Key, e.Value)).ToList();
        }
    }
}
