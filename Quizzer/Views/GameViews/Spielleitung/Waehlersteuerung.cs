using Quizzer.Base;
using Quizzer.DataModels.Models.Base;

namespace Quizzer.Views.GameViews.Spielleitung
{
    /// <summary>Wer als Nächstes die Frage wählt - auch am Spielerbildschirm (M30).</summary>
    public sealed class Waehlersteuerung : UcViewModelBase
    {
        private readonly ISpielleitung leitung;

        internal Waehlersteuerung(ISpielleitung leitung) => this.leitung = leitung;

        private Game? Game => leitung.Game;

        /// <summary>Der Mitspieler, der gerade wählt, oder <c>null</c>.</summary>
        public Player? Spieler => Game is { } spiel ? spiel.Players.FirstOrDefault(p => p.Id == spiel.CurrentChoosingPlayerId) : null;

        /// <summary>Name und Anzeigename des Wählers, untereinander - einmal, wenn beide gleich sind.</summary>
        public string Text => Spieler switch
        {
            null => "Noch nicht festgelegt",
            { DisplayName: { Length: > 0 } anzeigename } spieler when anzeigename != spieler.Designation => $"{spieler.Designation}{Environment.NewLine}{anzeigename}",
            var spieler => $"{spieler.Designation}",
        };

        /// <summary>Beim Öffnen: hat das Spiel noch keinen Wähler, entscheidet das Los.</summary>
        internal void LegeFest()
        {
            if (Game is not { } spiel)
                return;

            var spieler = spiel.Players.ToArray();

            if (spiel.RegularChoosingPlayerId == Guid.Empty && spieler.Length > 0)
                spiel.RegularChoosingPlayerId = Lose(spieler).Id;

            if (spiel.CurrentChoosingPlayerId == Guid.Empty)
                spiel.CurrentChoosingPlayerId = spiel.RegularChoosingPlayerId;

            leitung.ChoosingPlayerChanged();
        }

        /// <summary>Nach einer Zelle: wer sie gewonnen hat, wählt; ohne Gewinner der Nächste in der festen Folge.</summary>
        internal async Task RueckeWeiterAsync(IReadOnlyList<Player> gewinner)
        {
            if (Game is not { } spiel)
                return;

            if (gewinner.Count > 0)
                WaehleUnterGewinnern(spiel, gewinner);
            else
                WaehleNaechsten(spiel);

            await leitung.VMSaveAsync();
            leitung.ChoosingPlayerChanged();
        }

        /// <summary>Bei mehreren Gewinnern bleibt der bisherige Wähler, wenn er darunter ist; sonst das Los.</summary>
        private static void WaehleUnterGewinnern(Game spiel, IReadOnlyList<Player> gewinner)
        {
            if (gewinner.Any(g => g.Id == spiel.CurrentChoosingPlayerId))
                return;

            spiel.CurrentChoosingPlayerId = Lose(gewinner).Id;
        }

        private static void WaehleNaechsten(Game spiel)
        {
            var spieler = spiel.Players.ToArray();

            if (spieler.Length == 0)
                return;

            var stelle = Array.FindIndex(spieler, p => p.Id == spiel.RegularChoosingPlayerId);

            // Wer an der Reihe war, spielt nicht mehr mit: der Erste wählt, die feste Folge bleibt.
            if (stelle == -1)
            {
                spiel.CurrentChoosingPlayerId = spieler[0].Id;
                return;
            }

            spiel.CurrentChoosingPlayerId = spieler[(stelle + 1) % spieler.Length].Id;
            spiel.RegularChoosingPlayerId = spiel.CurrentChoosingPlayerId;
        }

        private static Player Lose(IReadOnlyList<Player> spieler) => spieler[Random.Shared.Next(spieler.Count)];

        internal void Melde()
        {
            OnPropertyChanged(nameof(Text));
            OnPropertyChanged(nameof(Spieler));
        }
    }
}
