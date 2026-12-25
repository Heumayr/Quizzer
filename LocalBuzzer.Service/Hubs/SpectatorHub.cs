using LocalBuzzer.Service.Base;
using LocalBuzzer.Service.Base.Publikum;
using LocalBuzzer.Service.Hubs.Accessors;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Quizzer.DataModels.Models.Buzzer;

namespace LocalBuzzer.Service.Hubs
{
    /// <summary>
    /// Der Hub der Zuschauer (E07): wer ohne Spielerplatz verbunden ist, kann hier genau eines - abstimmen. Ein eigener Hub
    /// statt einer Rolle in <see cref="BuzzerHub"/>: dessen Methoden sind von hier aus gar nicht erreichbar.
    /// </summary>
    public sealed class SpectatorHub(
        LayoutStateManager states, PlayerConnectionRegistry players, GameAccessor game, BuzzerEventBus bus,
        IHubContext<BuzzerHub> playerHub, ILogger<SpectatorHub> logger) : Hub
    {
        public const string NoGameMessage = "Kein Spiel geladen – der Spielleiter muss zuerst ein Spiel öffnen.";

        public const string NoIdMessage = "Die Zuschauer-Kennung fehlt – bitte neu verbinden.";

        public const string TooManyMessage = "Von hier schauen schon zu viele zu – bitte ein anderes Fenster schließen.";

        public const string ReplacedMessage = "Du schaust inzwischen in einem anderen Fenster zu.";

        public override async Task OnConnectedAsync()
        {
            var zuschauer = Resolve();

            if (!states.Audience.Spectators.TryJoin(Context.ConnectionId, zuschauer, out var abgeloest))
                throw new HubException(TooManyMessage);

            try
            {
                if (abgeloest != null)
                    await NotifyReplacedAsync(abgeloest);

                await SendOwnStateAsync(zuschauer);
                await base.OnConnectedAsync();
            }
            catch
            {
                states.Audience.Spectators.Leave(Context.ConnectionId);
                throw;
            }

            bus.OnSpectatorsChanged(states.Audience.Spectators.Count);
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            if (states.Audience.Spectators.Leave(Context.ConnectionId))
                bus.OnSpectatorsChanged(states.Audience.Spectators.Count);

            await base.OnDisconnectedAsync(exception);
        }

        /// <summary>Eine Stimme. Der Zuschauer bekommt immer seinen Stand zurueck - darin die Stimme, die zaehlt.</summary>
        public async Task Vote(AudienceBallot? stimme)
        {
            if (states.Audience.Spectators.Find(Context.ConnectionId) is not { } zuschauer)
                return;

            var gezaehlt = states.Audience.TryVote(zuschauer, stimme);
            await SendOwnStateAsync(zuschauer);

            if (gezaehlt)
                await SendToWaitingAskersAsync();
        }

        private Task SendOwnStateAsync(Spectator zuschauer)
            => Clients.Caller.SendAsync(SpectatorSender.SpectatorState, states.Audience.StateFor(zuschauer.Id));

        /// <summary>„7 von 12 haben abgestimmt" - nur an die Telefone, die noch nachsehen koennen.</summary>
        private async Task SendToWaitingAskersAsync()
        {
            var wartende = states.Audience.WaitingAskers();

            foreach (var (verbindung, spieler) in players.Snapshot().Where(v => wartende.Contains(v.Player.Id)))
                await playerHub.Clients.Client(verbindung).SendAsync(ClientStateSender.StateChanged, states.CreateClientState(spieler));
        }

        /// <summary>Die Kennung heisst in der Adresse <c>kennung</c> - <c>id</c> gehoert SignalR selbst.</summary>
        private Spectator Resolve()
        {
            if (game.GetGame?.Invoke() == null)
                throw new HubException(NoGameMessage);

            var http = Context.GetHttpContext();

            if (!Guid.TryParse(http?.Request.Query["kennung"].ToString(), out var id) || id == Guid.Empty)
                throw new HubException(NoIdMessage);

            return new Spectator(id, http?.Connection.RemoteIpAddress?.ToString() ?? "unbekannt");
        }

        /// <summary>Wie <see cref="BuzzerHub"/>: die alte Verbindung ist meist schon tot, das haelt die neue nicht auf.</summary>
        private async Task NotifyReplacedAsync(string verbindung)
        {
            try
            {
                await Clients.Client(verbindung).SendAsync("Replaced", ReplacedMessage);
            }
            catch (Exception ex)
            {
                logger.LogDebug(ex, "Abgeloester Zuschauer {ConnectionId} war nicht mehr erreichbar.", verbindung);
            }
        }
    }
}
