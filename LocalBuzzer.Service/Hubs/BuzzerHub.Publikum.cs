using LocalBuzzer.Service.Base;

namespace LocalBuzzer.Service.Hubs
{
    /// <summary>Der Eingang des Publikumsjokers am Telefon des Spielers (E07) - alles Weitere in <c>AudiencePoll</c>.</summary>
    public sealed partial class BuzzerHub
    {
        /// <summary>Der eine Blick auf das Ergebnis. <paramref name="resetCount"/> ist die Runde, die das Telefon sah.</summary>
        public async Task PublikumAnsehen(int? resetCount)
        {
            if (!_registry.TryGetPlayer(Context.ConnectionId, out var player))
                return;

            _stateManager.Audience.TryLook(player.Id, resetCount);
            await ClientStateSender.SendToAsync(Clients, Context.ConnectionId, _registry, _stateManager);
        }
    }
}
