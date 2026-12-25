using LocalBuzzer.Service.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace LocalBuzzer.Service.Base.Publikum
{
    /// <summary>Schickt jedem Zuschauer seinen Zustand (E07) - ueberall dort, wo auch die Spieler ihren bekommen.</summary>
    public sealed class SpectatorSender(IHubContext<SpectatorHub> hub, LayoutStateManager states)
    {
        public const string SpectatorState = "SpectatorState";

        public async Task SendToEachAsync(CancellationToken ct = default)
        {
            foreach (var (verbindung, zuschauer) in states.Audience.Spectators.Snapshot())
                await hub.Clients.Client(verbindung).SendAsync(SpectatorState, states.Audience.StateFor(zuschauer.Id), ct);
        }
    }
}
