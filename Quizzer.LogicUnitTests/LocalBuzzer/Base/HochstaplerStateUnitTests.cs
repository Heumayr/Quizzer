using LocalBuzzer.Service.Base.States.Minispiele;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;

namespace Quizzer.LogicUnitTests.LocalBuzzer.Base
{
    /// <summary>Hochstapler am Server (M53): den Begriff bekommt er nicht, und kein anderes Telefon erfaehrt vor dem Ende, wer es ist.</summary>
    [TestClass]
    public class HochstaplerStateUnitTests
    {
        /// <summary>Der Wurf 1 macht Bert zum Hochstapler.</summary>
        private static Partypruefstand Neu() => new(MinigameKind.Impostor, 2, ["Leuchtturm", "Regenbogen"], zufall: (_, _) => 1);

        private static ImpostorClientInfo Info(Partypruefstand p, Player? spieler) => p.Info<ImpostorClientInfo>(spieler);

        private static void BisZurWahl(Partypruefstand p)
        {
            p.Starte();
            foreach (var s in p.Spieler)
                Assert.IsTrue(p.Gib(s, new { ready = true }).Accepted);
            Assert.AreEqual(MinigamePhase.RoundOver, p.Spiel.Phase, "Alle bereit schliesst die Phase nicht.");
            Assert.IsTrue(p.Spieler.All(x => Info(p, x).ImpostorName == null), "Zwischen Reden und Abstimmen steht der Hochstapler schon da.");
            Assert.IsNull(((ImpostorRules)p.Spiel.Rules!).Auswertung);
            p.Starte();
        }

        [TestMethod]
        public void EveryoneButOneGetsTheTermAndNoStateGivesTheImpostorAway()
        {
            var p = Neu();
            p.Starte();

            Assert.IsTrue(Info(p, p.Bert).IsImpostor);
            Assert.IsFalse(p.Alles(p.Bert).Contains("Leuchtturm"), "Der Hochstapler bekommt den Begriff.");
            Assert.IsFalse(p.Alles(null).Contains("Leuchtturm"), "Der Blick von aussen zeigt den Begriff.");

            foreach (var s in new[] { p.Anna, p.Carl, p.Dora })
            {
                Assert.AreEqual("Leuchtturm", Info(p, s).Term);
                Assert.IsFalse(Info(p, s).IsImpostor);
                Assert.IsNull(Info(p, s).ImpostorName);
                Assert.IsFalse(p.Alles(s).Contains(p.Bert.Id.ToString()) || p.Alles(s).Contains("Bert"), "Ein fremdes Telefon erfaehrt vom Hochstapler.");
            }

            Assert.IsNull(((ImpostorRules)p.Spiel.Rules!).Auswertung, "Der Beamer koennte es vor der Wahl sehen.");
            Assert.AreEqual((p.Bert.Id, "Leuchtturm"), ((ImpostorRules)p.Spiel.Rules!).Geheimnis);
        }

        [TestMethod]
        public void EachPhaseTakesOnlyItsOwnSubmissionsAndNobodyAccusesHimself()
        {
            var p = Neu();
            p.Starte();
            Assert.IsFalse(p.Gib(p.Anna, new { suspect = p.Bert.Id }).Accepted, "In Phase 1 wird schon abgestimmt.");
            Assert.IsFalse(p.Gib(p.Anna, new { }).Accepted);
            foreach (var s in p.Spieler)
                p.Gib(s, new { ready = true });

            p.Starte();
            Assert.IsFalse(p.Gib(p.Anna, new { ready = true }).Accepted);
            Assert.IsFalse(p.Gib(p.Anna, new { suspect = p.Anna.Id }).Accepted, "Man kann sich selbst waehlen.");
            Assert.IsFalse(p.Gib(p.Anna, new { suspect = Guid.NewGuid() }).Accepted, "Ein Fremder steht zur Wahl.");
            CollectionAssert.AreEqual(new[] { "Bert", "Carl", "Dora" }, Info(p, p.Anna).Candidates.Select(c => c.Name).ToList());
            Assert.IsTrue(p.Gib(p.Anna, new { suspect = p.Bert.Id }).Accepted);
            Assert.IsFalse(p.Gib(p.Anna, new { suspect = p.Carl.Id }).Accepted, "Eine zweite Stimme zaehlt.");
            Assert.IsNull(Info(p, p.Carl).ImpostorName, "Mitten in der Wahl steht die Aufloesung da.");
        }

        [TestMethod]
        public void AfterTheVoteEveryoneLearnsWhoItWasAndWhoWon()
        {
            var p = Neu();
            BisZurWahl(p);
            p.Gib(p.Anna, new { suspect = p.Bert.Id });
            p.Gib(p.Bert, new { suspect = p.Anna.Id });
            p.Gib(p.Carl, new { suspect = p.Bert.Id });
            Assert.IsNotNull(p.Gib(p.Dora, new { suspect = p.Anna.Id }).Closed);

            var runde = ((ImpostorRules)p.Spiel.Rules!).Auswertung!;
            Assert.AreEqual(p.Bert.Id, runde.Hochstapler);
            Assert.IsFalse(runde.Entlarvt, "Bei Gleichstand (2 zu 2) ist er nicht entlarvt.");

            Assert.AreEqual("Bert", Info(p, p.Dora).ImpostorName);
            Assert.AreEqual("Leuchtturm", Info(p, p.Bert).Solution);
            CollectionAssert.AreEqual(new[] { true, true, true, false }, p.Spieler.Select(s => Info(p, s).IsWinner).ToList());
        }

        [TestMethod]
        public void ARepeatedFirstPhaseTakesANewTermAndAnAbortShowsNothing()
        {
            var p = Neu();
            p.Starte();
            Assert.IsTrue(p.Spiel.RepeatRound());
            p.Uhr.Vor(Partypruefstand.Vorlauf);
            Assert.AreEqual("Regenbogen", Info(p, p.Anna).Term);

            p.Spiel.Abort();
            Assert.IsNull(Info(p, p.Anna).Term);
            Assert.IsNull(Info(p, p.Anna).Solution);
            Assert.IsFalse(Info(p, p.Bert).IsImpostor);
        }

        [TestMethod]
        public void OnlyAConnectedPhoneBecomesTheImpostor()
        {
            var p = Neu();
            p.Bert.ConnectionState = PlayerConnection.Disconnected;
            p.Starte();
            Assert.IsTrue(Info(p, p.Carl).IsImpostor, "Der getrennte Bert zaehlt beim Losen mit.");
        }
    }
}
