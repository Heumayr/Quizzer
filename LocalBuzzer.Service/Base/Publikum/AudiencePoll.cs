using LocalBuzzer.Service.Base.States.Minispiele;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Buzzer;

namespace LocalBuzzer.Service.Base.Publikum
{
    /// <summary>
    /// Die Abstimmung des Publikums an einer Multiple-Choice-Frage (E07): jeder Zuschauer hat eine Stimme, umstimmen geht, bis
    /// die Runde zu ist. Das Ergebnis sieht vorher nur ein Spieler mit eingeloestem Publikumsjoker, und der genau einmal - als
    /// Stand dieses Augenblicks. Das Publikum selbst sieht es nach dem Schliessen.
    /// <para>
    /// Welche Frage abgestimmt wird, sagt das WPF (<see cref="Open"/>); auch andere Fragen benutzen die Tastenwahl.
    /// Gelesen und geschrieben von den Hub-Threads und dem Oberflaechen-Thread; Reihenfolge der Sperren immer erst die der
    /// Runde (<see cref="LayoutStateManager.TrySubmit"/>), dann <see cref="gate"/>.
    /// </para>
    /// </summary>
    public sealed class AudiencePoll
    {
        /// <summary>So viele Stimmen nimmt ein Zuschauer je <see cref="Window"/> an - jede geht an die Telefone mit Joker.</summary>
        public const int MaxVotesPerWindow = 5;

        public static readonly TimeSpan Window = TimeSpan.FromSeconds(10);

        private sealed record Vote(string Key, string Address);

        private readonly object gate = new();
        private readonly LayoutStateManager states;
        private readonly long start = TimeProvider.System.GetTimestamp();
        private readonly Dictionary<Guid, Vote> votes = new();
        private readonly Dictionary<Guid, SlidingRateLimit> takt = new();
        private readonly Dictionary<Guid, List<AudienceRow>> looks = new();
        private HashSet<Guid> askers = new();
        private Guid? question;

        public AudiencePoll(LayoutStateManager states)
        {
            ArgumentNullException.ThrowIfNull(states);
            this.states = states;
        }

        public SpectatorRegistry Spectators { get; } = new();

        // --- Das Spielleiterfenster ---

        /// <summary>Ueber diese Frage stimmt das Publikum ab, sobald ihre Tasten auf den Telefonen liegen.</summary>
        public void Open(Guid questionId)
        {
            lock (gate) question = questionId;
        }

        /// <summary>Diese Spieler haben fuer die Frage den Publikumsjoker eingeloest - jeder darf einmal nachsehen.</summary>
        public void SetAskers(IEnumerable<Guid> spieler)
        {
            ArgumentNullException.ThrowIfNull(spieler);

            lock (gate)
            {
                askers = spieler.ToHashSet();
                looks.Clear();
            }
        }

        /// <summary>Die Frage ist verlassen.</summary>
        public void Close()
        {
            lock (gate)
            {
                question = null;
                askers = new();
                looks.Clear();
                Clear();
            }
        }

        /// <summary>Eine neue Runde stimmt neu ab. Wer schon nachgesehen hat, behaelt seinen Stand - und nur den.</summary>
        internal void Reopen()
        {
            lock (gate) Clear();
        }

        // Die Grenze zaehlt je Runde (wie TeamVoteBoard.Reopen).
        private void Clear()
        {
            votes.Clear();
            takt.Clear();
        }

        // --- Die Telefone ---

        /// <summary>Nimmt die Stimme eines Zuschauers; <c>false</c>: verworfen, es zaehlt weiter die alte.</summary>
        public bool TryVote(Spectator zuschauer, AudienceBallot? stimme)
        {
            ArgumentNullException.ThrowIfNull(zuschauer);

            return stimme?.Key is { } key && states.TrySubmit(stimme.ResetCount, () => Count(zuschauer, key), out _);
        }

        private bool Count(Spectator zuschauer, string key)
        {
            lock (gate)
            {
                if (Options()?.ContainsKey(key) != true || !IsOpen)
                    return false;

                // Je Adresse, nicht nur je Verbindung: sonst stimmt ein Telefon mit immer neuer Kennung beliebig oft.
                if (!votes.ContainsKey(zuschauer.Id)
                    && (votes.Count >= SpectatorRegistry.MaxTotal
                        || votes.Values.Count(v => v.Address == zuschauer.Address) >= SpectatorRegistry.MaxPerAddress))
                    return false;

                if (!takt.TryGetValue(zuschauer.Id, out var grenze))
                    takt[zuschauer.Id] = grenze = new(MaxVotesPerWindow, Window);

                if (!grenze.TryTake(TimeProvider.System.GetElapsedTime(start)))
                    return false;

                votes[zuschauer.Id] = new(key, zuschauer.Address);
                return true;
            }
        }

        /// <summary>
        /// Der eine Blick auf das Ergebnis: haelt den Stand dieses Augenblicks fest. <c>false</c> ohne Joker, beim zweiten Mal,
        /// ohne eine einzige Stimme (der Blick waere verschenkt) und wenn die Runde zu ist.
        /// </summary>
        public bool TryLook(Guid spieler, int? resetCount)
            => states.TrySubmit(resetCount, () =>
            {
                lock (gate)
                {
                    if (Options() is not { } optionen || !CanLook(spieler))
                        return false;

                    looks[spieler] = Tally(optionen);
                    return true;
                }
            }, out _);

        private bool CanLook(Guid spieler) => askers.Contains(spieler) && !looks.ContainsKey(spieler) && votes.Count > 0 && IsOpen;

        /// <summary>Wer noch nachsehen kann - sein Telefon zaehlt die Stimmen mit.</summary>
        public IReadOnlyCollection<Guid> WaitingAskers()
        {
            lock (gate) return askers.Where(id => !looks.ContainsKey(id)).ToList();
        }

        /// <summary>Was das Telefon dieses Spielers vom Publikum sieht; <c>null</c> ohne Joker oder ohne Abstimmung.</summary>
        public AudienceClientInfo? InfoFor(Guid spieler)
        {
            lock (gate)
            {
                if (!askers.Contains(spieler) || Options() == null)
                    return null;

                return new AudienceClientInfo
                {
                    Voted = votes.Count,
                    Of = votes.Keys.Union(Spectators.Snapshot().Select(s => s.Spectator.Id)).Count(),
                    CanLook = CanLook(spieler),
                    Looked = looks.ContainsKey(spieler),
                    Rows = looks.GetValueOrDefault(spieler)?.ToList() ?? new(),
                };
            }
        }

        /// <summary>Was dieser Zuschauer sieht.</summary>
        public SpectatorStateDto StateFor(Guid zuschauer)
        {
            var zustand = new SpectatorStateDto { ResetCount = states.ResetCount, AnimationScheme = states.AnimationScheme };

            lock (gate)
            {
                if (Options() is not { } optionen)
                    return zustand;

                zustand.ShowDesignations = states.BuzzerKeySelector.Infos.ShowDesignations;
                zustand.Options = optionen.ToDictionary(o => o.Key, o => zustand.ShowDesignations ? o.Value : string.Empty);
                zustand.Open = IsOpen;
                zustand.OwnKey = votes.GetValueOrDefault(zuschauer)?.Key;
                zustand.Results = !zustand.Open && votes.Count > 0 ? Tally(optionen) : new();
                return zustand;
            }
        }

        /// <summary>Die Tasten der Frage, ueber die abgestimmt wird; <c>null</c>, solange sie nicht auf den Telefonen liegen.</summary>
        private IReadOnlyDictionary<string, string>? Options()
            => question is { } id && states.CurrentLayout == BuzzerControlsLayout.KeySelect ? states.BuzzerKeySelector.OptionsOf(id) : null;

        private bool IsOpen => !states.AllLocked && !states.ZeitAbgelaufen && !states.BuzzerKeySelector.Locked;

        private List<AudienceRow> Tally(IReadOnlyDictionary<string, string> optionen)
            => optionen.Keys
                .Select(key => (Key: key, Votes: votes.Values.Count(v => v.Key == key)))
                .Select(z => new AudienceRow
                {
                    Key = z.Key,
                    Votes = z.Votes,
                    Percent = (int)Math.Round(100.0 * z.Votes / votes.Count, MidpointRounding.AwayFromZero),
                })
                .ToList();
    }
}
