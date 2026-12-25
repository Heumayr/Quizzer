using LocalBuzzer.Service.Base.States.Minispiele;
using LocalBuzzer.Service.Hubs.Accessors;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Minispiele;
using System.Text.Json;

namespace Quizzer.LogicUnitTests.LocalBuzzer.Base
{
    /// <summary>Der Pruefstand der Partyspiele (M53): vier verbundene Spieler am Rahmen, eine Uhr zum Vorstellen, ein Zufall nach Wahl.</summary>
    internal sealed class Partypruefstand
    {
        public static readonly TimeSpan Vorlauf = TimeSpan.FromSeconds(3);

        /// <param name="zufall">Ohne Angabe immer der kleinste Wurf.</param>
        public Partypruefstand(MinigameKind art, int runden, string[]? zeilen = null, int dauer = 60, Func<int, int, int>? zufall = null)
        {
            Art = art;
            Spieler = [.. new[] { "Anna", "Bert", "Carl", "Dora" }.Select(n =>
                new Player { Id = Guid.NewGuid(), Designation = n, DisplayName = n, ConnectionState = PlayerConnection.Connected })];

            var game = new Game { Id = Guid.NewGuid() };
            foreach (var p in Spieler)
                game.PlayerXGames.Add(new PlayerXGame { Id = Guid.NewGuid(), GameId = game.Id, PlayerId = p.Id, Player = p });

            Spiel = new(new GameAccessor { GetGame = () => game }) { Zufall = zufall ?? ((a, _) => a), Uhr = Uhr };
            Spiel.Configure(new MinigameSetup(art, "Titel", "Regel", runden, DurationSeconds: dauer, TriggerPlayerId: Spieler[0].Id,
                Content: [.. (zeilen ?? []).Select(z => new MinispielZeile(z, false))]));
            Spiel.Reset();
        }

        public MinigameKind Art { get; }

        public List<Player> Spieler { get; }

        public StellbareUhr Uhr { get; } = new();

        public MinigameState Spiel { get; }

        public Player Anna => Spieler[0];

        public Player Bert => Spieler[1];

        public Player Carl => Spieler[2];

        public Player Dora => Spieler[3];

        /// <summary>Startet die naechste Runde und laesst den Countdown ablaufen.</summary>
        public void Starte()
        {
            Assert.IsTrue(Spiel.StartNextRound(), "Die Runde liess sich nicht starten.");
            Uhr.Vor(Vorlauf);
        }

        public MinigameSubmitResult Gib(Player p, object nutzlast)
            => Spiel.Submit(p, new MinigameAction
            {
                Kind = Art,
                Durchgang = Spiel.Durchgang,
                Payload = JsonSerializer.SerializeToElement(nutzlast),
            });

        public T Info<T>(Player? p) => (T)((MinigameClientInfo)Spiel.InfoFor(p)).KindInfo!;

        /// <summary>Alles, was dieses Telefon bekommt, als Text - fuer die Suche nach Geheimem.</summary>
        public string Alles(Player? p) => KartoffelPruefstand.Json(Spiel, p);
    }
}
