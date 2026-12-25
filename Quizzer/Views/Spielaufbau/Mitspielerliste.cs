using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Controller.TypedControllers;

namespace Quizzer.Views.Spielaufbau
{
    /// <summary>
    /// Gamemaster und Mitspieler des Spiels, nur zur Ansicht: der Gamemaster ist, wer das Spiel anlegt, die Mitspieler
    /// kommen beim Start dazu (M9).
    /// </summary>
    public sealed class Mitspielerliste(ISpielaufbauFenster fenster) : UcViewModelBase
    {
        private List<Player> alle = [];

        private Game? Game => fenster.Spiel;

        /// <summary>Die Mitspieler vom letzten Start.</summary>
        public IReadOnlyList<Player> Mitspieler { get; private set; } = [];

        public string GameMasterName
        {
            get
            {
                var id = Game?.ModeratorPlayerId;
                if (id == null || id == Guid.Empty)
                    return "(noch niemand - wird beim Start gesetzt)";

                return alle.FirstOrDefault(p => p.Id == id)?.CalculatedDisplayName
                    ?? Game?.Moderator?.CalculatedDisplayName
                    ?? "(unbekannt)";
            }
        }

        internal async Task LadeAsync()
        {
            using var ctrl = new PlayersController();
            alle = (await ctrl.GetAllAsync()).ToList();
        }

        /// <summary>Zieht die Liste nach. Wer mitspielt, leitet nicht: ein solcher Gamemaster wird vom Spiel genommen.</summary>
        internal void Aktualisiere()
        {
            var ids = Game?.Players.Select(p => p.Id).ToHashSet() ?? [];
            Mitspieler = alle.Where(p => ids.Contains(p.Id)).ToList();

            if (Game?.ModeratorPlayerId is { } leiter && leiter != Guid.Empty && Mitspieler.Any(p => p.Id == leiter))
            {
                Game.ModeratorPlayerId = Guid.Empty;
                Game.Moderator = null;
            }

            OnPropertyChanged(string.Empty);
        }
    }
}
