using LocalBuzzer.Service.Base.States.Minispiele;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;

namespace Quizzer.LogicUnitTests.LocalBuzzer.Base
{
    /// <summary>„Höher oder tiefer“ am Server (M53): der naechste Wert bleibt geheim, wer falsch liegt oder schweigt, ist raus.</summary>
    [TestClass]
    public class HoeherTieferStateUnitTests
    {
        /// <summary>Der groesste Wurf laesst die Reihenfolge beim Mischen stehen: 10, 20, 5, 7, 7.</summary>
        private static Partypruefstand Neu(int runden = 4)
            => new(MinigameKind.HigherLower, runden, ["A1 = 10 kg", "B1 = 20 kg", "kaputt", "C1 = 5 kg", "D1 = 7777 kg", "E1 = 7777 kg"], zufall: (_, b) => b - 1);

        private static HigherLowerClientInfo Info(Partypruefstand p, Player? spieler) => p.Info<HigherLowerClientInfo>(spieler);

        private static void Runde(Partypruefstand p, params (Player Wer, bool Hoeher)[] wahl)
        {
            p.Starte();
            foreach (var (wer, hoeher) in wahl)
                Assert.IsTrue(p.Gib(wer, new { higher = hoeher }).Accepted, $"{wer.Designation} darf nicht waehlen.");
            if (p.Spiel.Phase == MinigamePhase.Running)
                p.Spiel.CloseRound();
        }

        [TestMethod]
        public void TheNextValueStaysSecretUntilTheRoundIsOver()
        {
            var p = Neu();
            p.Starte();

            foreach (var s in p.Spieler.Append(null))
            {
                Assert.AreEqual("10 kg", Info(p, s).CurrentValue);
                Assert.AreEqual("B1", Info(p, s).NextName);
                Assert.IsFalse(p.Alles(s).Contains("20 kg"), "Der naechste Wert steht im Zustand.");
            }

            p.Gib(p.Anna, new { higher = true });
            Assert.IsNull(Info(p, p.Anna).OwnCorrect, "Nach der eigenen Wahl weiss das Telefon schon, ob sie stimmt.");
            p.Spiel.CloseRound();
            Assert.AreEqual("20 kg", Info(p, p.Anna).NextValue);
            Assert.IsTrue(Info(p, p.Anna).OwnCorrect);
        }

        [TestMethod]
        public void WhoIsWrongOrSilentIsOutAndTheLastOneWins()
        {
            var p = Neu();
            Runde(p, (p.Anna, true), (p.Bert, true), (p.Carl, false));
            Assert.IsNull(Info(p, p.Dora).OwnCorrect);
            CollectionAssert.AreEqual(new[] { true, true, false, false }, p.Spieler.Select(s => Info(p, s).StillIn).ToList());

            p.Starte();
            Assert.IsFalse(p.Gib(p.Carl, new { higher = false }).Accepted, "Wer raus ist, spielt weiter.");
            StringAssert.Contains(((MinigameClientInfo)p.Spiel.InfoFor(p.Carl)).WatcherText, "Du bist raus");
            p.Gib(p.Anna, new { higher = false });
            Assert.IsNotNull(p.Gib(p.Bert, new { higher = true }).Closed, "Die Runde wartet auf Ausgeschiedene.");

            Assert.AreEqual(MinigamePhase.Finished, p.Spiel.Phase, "Mit einem Uebrigen ist nicht Schluss.");
            CollectionAssert.AreEqual(new[] { true, false, false, false }, p.Spieler.Select(s => Info(p, s).IsWinner).ToList());
            CollectionAssert.AreEqual(new[] { "Anna" }, Info(p, p.Dora).WinnerNames);
        }

        [TestMethod]
        public void EqualValuesAcceptBothAndTheValuesRunOut()
        {
            var p = Neu();
            Runde(p, (p.Anna, true), (p.Bert, true));
            Runde(p, (p.Anna, false), (p.Bert, false));
            Runde(p, (p.Anna, true), (p.Bert, true));
            Runde(p, (p.Anna, true), (p.Bert, false));

            Assert.AreEqual(MinigamePhase.Finished, p.Spiel.Phase);
            CollectionAssert.AreEqual(new[] { "Anna", "Bert" }, Info(p, null).WinnerNames.Count == 0 ? Info(p, p.Anna).WinnerNames : []);
        }

        /// <summary>Weniger lesbare Werte als eingestellte Runden: Schluss, sobald sie ausgehen.</summary>
        [TestMethod]
        public void TheGameEndsWithTheLastReadableValue()
        {
            var p = Neu(runden: 9);
            for (var i = 0; i < 3; i++)
            {
                Runde(p, (p.Anna, i != 1), (p.Bert, i != 1));
                Assert.AreEqual(MinigamePhase.RoundOver, p.Spiel.Phase);
            }

            Runde(p, (p.Anna, true), (p.Bert, true));
            Assert.AreEqual(MinigamePhase.Finished, p.Spiel.Phase);
        }

        [TestMethod]
        public void ARepeatedRoundBringsTheEliminatedBack()
        {
            var p = Neu();
            Runde(p, (p.Anna, true), (p.Bert, true), (p.Carl, false));
            Assert.IsTrue(p.Spiel.RepeatRound());
            p.Uhr.Vor(Partypruefstand.Vorlauf);
            Assert.IsTrue(p.Gib(p.Carl, new { higher = true }).Accepted);
            Assert.AreEqual("10 kg", Info(p, p.Carl).CurrentValue, "Eine Wiederholung nimmt einen anderen Wert.");
        }

        [TestMethod]
        public void AnAbortedRoundDoesNotShowTheValue()
        {
            var p = Neu();
            p.Starte();
            p.Spiel.Abort();
            Assert.IsFalse(p.Alles(p.Anna).Contains("20 kg"));
            Assert.IsFalse(p.Gib(p.Anna, new { }).Accepted);
        }
    }
}
