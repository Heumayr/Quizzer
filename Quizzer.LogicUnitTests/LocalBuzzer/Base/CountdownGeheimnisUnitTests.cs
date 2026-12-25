using LocalBuzzer.Service.Base;
using LocalBuzzer.Service.Base.States.Minispiele;
using LocalBuzzer.Service.Hubs.Accessors;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Minispiele;
using System.Text.RegularExpressions;

namespace Quizzer.LogicUnitTests.LocalBuzzer.Base
{
    /// <summary>
    /// Kein Minispiel verraet im Countdown etwas (F-M48-01). Je Art laufen zwei Runden, die sich in Inhalt und Zufall
    /// unterscheiden: bis zum Start muessen ihre Zustaende gleich sein. So faellt auch eine neue Art auf, die ihren Inhalt zu frueh schickt.
    /// </summary>
    [TestClass]
    public class CountdownGeheimnisUnitTests
    {
        private static readonly TimeSpan Vorlauf = TimeSpan.FromSeconds(3);
        private static readonly TimeSpan Wimpernschlag = TimeSpan.FromMilliseconds(1);

        private static readonly MinispielZeile[] Eins =
            [new("Spinnen haben acht Beine", true), new("Leuchtturm", false), new("Regenbogen", true), new("Kerzenlicht", false)];

        private static readonly MinispielZeile[] Zwei =
            [new("Wale sind Saeugetiere", true), new("Fahrradkette", false), new("Winterschlaf", true), new("Bilderrahmen", false)];

        private readonly StellbareUhr uhr = new();
        private readonly List<Player> spieler = [.. new[] { "Anna", "Bert", "Carl", "Dora" }.Select(Spieler)];

        private static Player Spieler(string name)
            => new() { Id = Guid.NewGuid(), Designation = name, DisplayName = name, ConnectionState = PlayerConnection.Connected };

        public static IEnumerable<object[]> Arten => Enum.GetValues<MinigameKind>().Where(a => a != MinigameKind.Majority).Select(a => new object[] { a });

        [TestMethod]
        [DynamicData(nameof(Arten))]
        public void NothingAboutTheRoundIsInAnyStateDuringTheCountdown(MinigameKind art)
        {
            var (erste, zweite) = StartePaar(art);
            Gleich(erste, zweite, "zu Beginn des Countdowns");

            uhr.Vor(Vorlauf - Wimpernschlag);
            Gleich(erste, zweite, "am Ende des Countdowns");

            var haeltZurueck = erste.Rules is IMinigameHiddenStartRules;
            Assert.AreEqual(haeltZurueck, erste.WithholdsStart, "Die Fristwache erfaehrt nicht, ob zum Start ein Versand aussteht.");

            uhr.Vor(Wimpernschlag);
            Assert.IsFalse(erste.WithholdsStart, "Nach dem Countdown haelt der Zustand noch etwas zurueck.");

            // Bei Bluff und „Wer von uns?“ schreibt in Runde 1 jeder selbst - was danach kommt, pruefen ihre eigenen Zustandstests.
            if (art is not (MinigameKind.Bluff or MinigameKind.WhoAmongUs))
                Assert.AreEqual(haeltZurueck, Alle.Any(p => Json(erste, p) != Json(zweite, p)),
                    "Entweder unterscheiden sich die Runden auch nach dem Start nicht, dann misst die Probe nichts - oder die Art haelt "
                    + "Inhalt zurueck, ohne IMinigameHiddenStartRules zu sein: dann schickt ihn niemand zum Start.");
        }

        /// <summary>Bestimmt der Spielleiter mitten in der Runde einen anderen, zaehlen die Telefone noch einmal herunter - auch dann vorher nichts.</summary>
        [TestMethod]
        [DataRow(MinigameKind.ExplainIt)]
        [DataRow(MinigameKind.Drawing)]
        [DataRow(MinigameKind.HotPotato)]
        public void ANewPlayerMidRoundSeesTheContentOnlyAfterTheSecondCountdown(MinigameKind art)
        {
            var (erste, zweite) = StartePaar(art);
            uhr.Vor(Vorlauf + TimeSpan.FromSeconds(2));

            foreach (var spiel in new[] { erste, zweite })
                Assert.IsTrue(spiel.SetPair(spieler[1].Id, null));

            Assert.IsTrue(erste.WithholdsStart, "Die Fristwache erfaehrt nichts vom zweiten Countdown.");
            Gleich(erste, zweite, "zu Beginn des zweiten Countdowns");
            uhr.Vor(Vorlauf - Wimpernschlag);
            Gleich(erste, zweite, "am Ende des zweiten Countdowns");

            uhr.Vor(Wimpernschlag);
            Assert.IsFalse(erste.WithholdsStart);
            Assert.AreNotEqual(Json(erste, spieler[1]), Json(zweite, spieler[1]), "Der Neue bekommt nach dem zweiten Countdown nichts.");
        }

        /// <summary>Der erste laeuft mit <see cref="Eins"/> und dem kleinsten Wurf, der zweite mit <see cref="Zwei"/> und dem groessten.</summary>
        private (MinigameState Erste, MinigameState Zweite) StartePaar(MinigameKind art)
        {
            var imTeam = MinigameProfiles.For(art).TeamScoring == MinispielTeamwertung.NurImTeamspiel;
            return (Starte(art, Zeilen(art, Eins), (a, _) => a, imTeam), Starte(art, Zeilen(art, Zwei), (_, b) => b - 1, imTeam));
        }

        /// <summary>„Höher oder tiefer“ liest nur Zeilen mit einer Zahl.</summary>
        private static MinispielZeile[] Zeilen(MinigameKind art, MinispielZeile[] inhalt)
            => art == MinigameKind.HigherLower ? [.. inhalt.Select((z, i) => new MinispielZeile($"{z.Text} = {i + z.Text.Length}", false))] : inhalt;

        private MinigameState Starte(MinigameKind art, MinispielZeile[] inhalt, Func<int, int, int> zufall, bool imTeam)
        {
            var game = new Game { Id = Guid.NewGuid(), IsTeamGame = imTeam };
            var teams = new[] { "Rot", "Blau" }.Select((n, i) => new GameTeam { Id = new Guid(i + 1, 0, 0, new byte[8]), GameId = game.Id, Name = n, ColorIndex = i }).ToList();
            if (imTeam)
                game.GameTeams.AddRange(teams);

            foreach (var (p, i) in spieler.Select((p, i) => (p, i)))
                game.PlayerXGames.Add(new PlayerXGame { Id = Guid.NewGuid(), GameId = game.Id, PlayerId = p.Id, Player = p, GameTeamId = imTeam ? teams[i % 2].Id : null });

            var aufstellung = TeamRoster.From(game);
            var zustand = new MinigameState(new GameAccessor { GetGame = () => game }, () => aufstellung) { Zufall = zufall, Uhr = uhr };
            zustand.Configure(new MinigameSetup(art, "Titel", "Regel", 2, DurationSeconds: 30, TriggerPlayerId: spieler[0].Id, Content: inhalt));
            zustand.Reset();

            // Duell und Teilen spielen sonst erst nach der Wahl am Telefon; eine Art ohne Gegenueber lehnt es ab.
            zustand.SetPair(spieler[0].Id, spieler[1].Id);
            Assert.IsTrue(zustand.StartNextRound(), "Die Runde liess sich nicht starten.");
            return zustand;
        }

        private IEnumerable<Player?> Alle => [.. spieler, null];

        private void Gleich(MinigameState erste, MinigameState zweite, string wann)
        {
            foreach (var p in Alle)
                Assert.AreEqual(Json(erste, p), Json(zweite, p), $"{wann}: der Zustand von {p?.Designation ?? "aussen"} verraet etwas ueber die Runde.");
        }

        /// <summary>
        /// Ohne die Wartezeit der Reaktion: das Signal schaltet das Telefon selbst, sonst zaehlte die Laufzeit des WLANs mit - es muss
        /// sie also vorher kennen. Die Zeit misst ohnehin das Telefon.
        /// </summary>
        private static string Json(MinigameState zustand, Player? p)
            => Regex.Replace(KartoffelPruefstand.Json(zustand, p), "\"WaitMs\":\\d+", "\"WaitMs\":0", RegexOptions.IgnoreCase);
    }
}
