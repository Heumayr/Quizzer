using LocalBuzzer.Service.Hubs.Accessors;
using Microsoft.AspNetCore.Routing;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using System;
using System.Collections.Generic;
using System.Text;

namespace LocalBuzzer.Service.Base.States
{
    public sealed class BuzzerState : IBuzzerLayoutState
    {
        private readonly GameAccessor _gameAccessor;
        private readonly AnswerLock _answerLock;
        private readonly TeamBuzzLock _teamLock;
        private readonly Func<TeamRoster> _teams;
        private readonly TimeProvider _time;
        private readonly HashSet<Guid> _late = [];
        private long _wonAt;

        public BuzzerState(GameAccessor gameAccessor, AnswerLock? answerLock = null, TeamBuzzLock? teamLock = null, Func<TeamRoster>? teams = null,
            TimeProvider? time = null)
        {
            _time = time ?? TimeProvider.System;
            _gameAccessor = gameAccessor;
            _answerLock = answerLock ?? new();
            _teamLock = teamLock ?? new();
            _teams = teams ?? (() => TeamRoster.Empty);
        }

        public BuzzerControlsLayout BuzzerControlsLayout => BuzzerControlsLayout.Buzzer;

        private Player? _winner;

        public bool Locked { get; set; }

        public Player? Winner => _winner;

        public object BuzzerStateInfo => Winner != null ? Winner.DisplayName : "";

        public bool TryBuzz(Player? player)
        {
            // M35 C3b: wer die Frage nicht beantworten darf, buzzert ins Leere.
            if (player == null || !_answerLock.Allows(player.Id)) return false;

            lock (this)
            {
                if (Locked) return false;

                // M37 T4: hat das Team bei dieser Frage schon gebuzzert, zaehlt es nicht. Geprueft und gesetzt unter dieser
                // Sperre: nur der Gewinner sperrt sein Team, nie einer, der zu spaet kam.
                var team = _teams().KeyFor(player.Id);
                if (team is { } schon && _teamLock.IsLocked(schon)) return false;

                Locked = true;
                _winner = player;
                _wonAt = _time.GetTimestamp();

                if (team is { } neu)
                    _teamLock.Lock(neu);

                return true;
            }
        }

        /// <summary>
        /// Wie viel später als der Gewinner <paramref name="player"/> gedrückt hat, gemessen am Eingang beim Server (M82) - <c>null</c>,
        /// wenn es nicht zählt: kein Gewinner, er selbst oder sein Team, gesperrt, oder schon einmal gemeldet.
        /// </summary>
        public TimeSpan? TakeLate(Player player)
        {
            lock (this)
            {
                if (_winner == null || _winner.Id == player.Id || !_answerLock.Allows(player.Id))
                    return null;

                // Wer im selben Team sitzt oder dessen Team schon dran war, käme auch nach dem Gewinner nicht dran.
                var teams = _teams();
                if (teams.KeyFor(player.Id) is { } team && (team == teams.KeyFor(_winner.Id) || _teamLock.IsLocked(team)))
                    return null;

                return _late.Add(player.Id) ? _time.GetElapsedTime(_wonAt) : null;
            }
        }

        public void Reset()
        {
            lock (this)
            {
                Locked = false;
                _winner = null;
                _late.Clear();
            }
        }

        public void ClearAndLock()
        {
            lock (this)
            {
                Locked = true;
                _winner = null;
                _late.Clear();
            }
        }

        public void LockAll()
        {
            Locked = true;
        }
    }
}