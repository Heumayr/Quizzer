using LocalBuzzer.Service.Base.States;
using LocalBuzzer.Service.Hubs.Accessors;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;

namespace Quizzer.LogicUnitTests.LocalBuzzer.Base.States
{
    /// <summary>
    /// Auf wen eine Runde wartet (M82): wer nie ein Telefon angemeldet hat, haelt sie nicht offen; ein getrenntes schon, denn
    /// meist ist nur der Bildschirm ausgegangen.
    /// </summary>
    [TestClass]
    public class RundenteilnehmerUnitTests
    {
        private static (GameAccessor Zugriff, List<Player> Spieler) Spiel(params PlayerConnection[] telefone)
        {
            var spiel = new Game { Id = Guid.NewGuid() };
            var spieler = telefone.Select((t, i) => new Player { Id = Guid.NewGuid(), Designation = $"Spieler {i + 1}", ConnectionState = t }).ToList();

            foreach (var s in spieler)
                spiel.PlayerXGames.Add(new PlayerXGame { Id = Guid.NewGuid(), GameId = spiel.Id, PlayerId = s.Id, Player = s });

            return (new GameAccessor { GetGame = () => spiel }, spieler);
        }

        private static bool SchliesstNachDenErstenZwei(BuzzerControlsLayout layout, PlayerConnection dritter)
        {
            var (zugriff, spieler) = Spiel(PlayerConnection.Connected, PlayerConnection.Connected, dritter);

            if (layout == BuzzerControlsLayout.Input)
            {
                var eingabe = new BuzzerInputState(zugriff);
                eingabe.SetInput(new() { PlayerId = spieler[0].Id, Player = spieler[0], Value = "1" });
                Assert.IsFalse(eingabe.Locked, "Bert ist verbunden und hat noch nichts abgegeben.");
                eingabe.SetInput(new() { PlayerId = spieler[1].Id, Player = spieler[1], Value = "2" }, out var geschlossen);
                Assert.AreEqual(eingabe.Locked, geschlossen);
                return eingabe.Locked;
            }

            var tasten = new BuzzerKeySelector(zugriff) { Infos = { KeysAndDesignations = new() { ["A"] = "Rom", ["B"] = "Wien" }, MaxAllowedSelections = 1 } };
            tasten.SetSelectedKeys(new() { PlayerId = spieler[0].Id, Player = spieler[0], SelectedKeys = ["A"] });
            Assert.IsFalse(tasten.Locked, "Bert ist verbunden und hat noch nichts abgegeben.");
            tasten.SetSelectedKeys(new() { PlayerId = spieler[1].Id, Player = spieler[1], SelectedKeys = ["B"] });
            return tasten.Locked;
        }

        [TestMethod]
        [DataRow(BuzzerControlsLayout.Input)]
        [DataRow(BuzzerControlsLayout.KeySelect)]
        public void OnlySomeoneWhoEverHadAPhoneKeepsTheRoundOpen(BuzzerControlsLayout layout)
        {
            Assert.IsTrue(SchliesstNachDenErstenZwei(layout, PlayerConnection.Unknown), "Die Runde wartet auf jemanden ohne Telefon.");
            Assert.IsFalse(SchliesstNachDenErstenZwei(layout, PlayerConnection.Disconnected), "Ein kurz getrenntes Telefon hat die Runde verloren.");
            Assert.IsFalse(SchliesstNachDenErstenZwei(layout, PlayerConnection.Connected));
        }
    }
}
