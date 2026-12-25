using LocalBuzzer.Service.Base.States.Minispiele;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Minispiele;

namespace Quizzer.LogicUnitTests.LocalBuzzer.Base
{
    /// <summary>„Wer von uns?“ am Server (M53): der Autor bleibt bis zum Ende der Runde geheim, und die persoenlichen Texte verschwinden.</summary>
    [TestClass]
    public class WerVonUnsStateUnitTests
    {
        private static Partypruefstand Neu() => new(MinigameKind.WhoAmongUs, 5);

        private static WhoAmongUsRules Regeln(Partypruefstand p) => (WhoAmongUsRules)p.Spiel.Rules!;

        private static WhoAmongUsClientInfo Info(Partypruefstand p, Player? spieler) => p.Info<WhoAmongUsClientInfo>(spieler);

        private static string Text(Player p) => $"Geheimnis-{p.Designation}";

        /// <summary>Alle schreiben, die erste Angabe wird geraten.</summary>
        private static Player BisZumRaten(Partypruefstand p, int schreiber = 4)
        {
            p.Starte();
            foreach (var s in p.Spieler.Take(schreiber))
                Assert.IsTrue(p.Gib(s, new { statement = Text(s) }).Accepted);

            if (p.Spiel.Phase == MinigamePhase.Running)
                p.Spiel.CloseRound();

            p.Starte();
            return p.Spieler.Single(s => Text(s) == Regeln(p).AktuelleAngabe);
        }

        [TestMethod]
        public void NobodyElseLearnsTheAuthorBeforeTheRoundEnds()
        {
            var p = Neu();
            var autor = BisZumRaten(p);
            var andere = p.Spieler.Where(s => s != autor).ToList();

            Assert.IsTrue(Info(p, autor).IsOwn);

            foreach (var s in andere.Append(null))
            {
                Assert.AreEqual(Text(autor), Info(p, s).Statement);
                Assert.IsFalse(Info(p, s).IsOwn);
                Assert.IsNull(Info(p, s).AuthorName);
                foreach (var fremder in p.Spieler.Where(x => x != autor))
                    Assert.IsFalse(p.Alles(s).Contains(Text(fremder)), "Eine spaetere Angabe steht schon im Zustand.");
            }

            Assert.IsFalse(p.Gib(andere[0], new { guess = andere[0].Id }).Accepted, "Man kann sich selbst tippen.");
            Assert.IsFalse(p.Gib(andere[0], new { guess = Guid.NewGuid() }).Accepted);
            Assert.IsFalse(p.Gib(andere[0], new { statement = "noch eine" }).Accepted, "Beim Raten wird noch geschrieben.");

            p.Gib(andere[0], new { guess = autor.Id });
            p.Gib(andere[1], new { guess = andere[0].Id });
            p.Gib(autor, new { guess = andere[0].Id });
            var zu = p.Gib(andere[2], new { guess = andere[0].Id }).Closed!;

            Assert.IsFalse(zu.Submissions.Values.Any(v => v.ToString()!.Contains("Geheimnis")), "Der Text geht in die Meldung an die Spielleiterseite.");
            Assert.AreEqual(autor.Designation, Info(p, andere[1]).AuthorName);
            Assert.IsTrue(Info(p, andere[0]).OwnRight);
            Assert.IsFalse(Info(p, andere[1]).OwnRight);
            Assert.IsFalse(Info(p, autor).Unrecognized);
        }

        /// <summary>Der Kern der Zusage an die Mitspieler: nach dem Schliessen der Frage steht kein Text mehr im Speicher.</summary>
        [TestMethod]
        public void ThePersonalTextsDisappearRoundByRoundAndCompletelyWhenTheQuestionCloses()
        {
            var p = Neu();
            var ersterAutor = BisZumRaten(p);
            Assert.AreEqual(4, Regeln(p).TexteImSpeicher);

            for (var uebrig = 3; uebrig >= 1; uebrig--)
            {
                p.Spiel.CloseRound();
                p.Starte();
                Assert.AreEqual(uebrig, Regeln(p).TexteImSpeicher, "Der Text der vorigen Runde ist mit dem Start der naechsten nicht weg.");
            }

            Assert.IsTrue(p.Spieler.All(s => !p.Alles(s).Contains(Text(ersterAutor))));
            p.Spiel.CloseRound();
            Assert.AreEqual(MinigamePhase.Finished, p.Spiel.Phase, "Nach der letzten Angabe ist nicht Schluss.");

            // Schliesst der Spielleiter die Frage, setzt der Rahmen das Minispiel zurueck.
            p.Spiel.ClearAndLock();
            Assert.AreEqual(0, Regeln(p).TexteImSpeicher);
            Assert.IsNull(Regeln(p).AktuelleAngabe);
        }

        [TestMethod]
        public void AnAbortForgetsEveryTextThatWasNotPlayed()
        {
            var laufend = Neu();
            BisZumRaten(laufend);
            laufend.Spiel.Abort();
            Assert.AreEqual(0, Regeln(laufend).TexteImSpeicher, "Mitten in der Runde abgebrochen.");

            var dazwischen = Neu();
            BisZumRaten(dazwischen);
            dazwischen.Spiel.CloseRound();
            dazwischen.Spiel.Abort();
            Assert.AreEqual(1, Regeln(dazwischen).TexteImSpeicher, "Zwischen zwei Runden abgebrochen: nur die aufgeloeste steht noch am Beamer.");
        }

        [TestMethod]
        public void TheGameEndsWithTheLastStatementHoweverManyThereAre()
        {
            var zwei = Neu();
            BisZumRaten(zwei, schreiber: 2);
            zwei.Spiel.CloseRound();
            Assert.AreEqual(MinigamePhase.RoundOver, zwei.Spiel.Phase);
            zwei.Starte();
            zwei.Spiel.CloseRound();
            Assert.AreEqual(MinigamePhase.Finished, zwei.Spiel.Phase, "Nach zwei Angaben kommt noch eine Runde.");
            Assert.AreEqual(2, Regeln(zwei).Gespielt.Count);

            var keine = Neu();
            keine.Starte();
            keine.Spiel.CloseRound();
            Assert.AreEqual(MinigamePhase.Finished, keine.Spiel.Phase, "Ohne Angaben ginge das Spiel weiter.");
        }

        [TestMethod]
        public void ARepeatedRoundAsksTheSameStatementAgainAndCountsOnce()
        {
            var p = Neu();
            var autor = BisZumRaten(p);
            var rater = p.Spieler.First(s => s != autor);
            p.Gib(rater, new { guess = autor.Id });
            p.Spiel.CloseRound();

            Assert.IsTrue(p.Spiel.RepeatRound());
            Assert.AreEqual(0, Regeln(p).Gespielt.Count, "Die alte Runde zaehlt noch mit.");
            Assert.AreEqual(Text(autor), Regeln(p).AktuelleAngabe);
            p.Uhr.Vor(Partypruefstand.Vorlauf);
            p.Spiel.CloseRound();
            Assert.IsFalse(Regeln(p).Gespielt.Single().Erkannt(rater.Id));
        }

        [TestMethod]
        public void AStatementIsOneCleanLineOfLimitedLength()
        {
            var p = Neu();
            p.Starte();
            Assert.IsFalse(p.Gib(p.Anna, new { statement = " \n !? " }).Accepted, "Ohne Buchstabe oder Ziffer ist es keine Angabe.");
            Assert.IsTrue(p.Gib(p.Anna, new { statement = "Ich  mag\nZüge " + new string('x', 200) }).Accepted);
            Assert.IsFalse(p.Gib(p.Anna, new { statement = "zweite" }).Accepted);
            p.Spiel.CloseRound();
            p.Starte();

            var text = Regeln(p).AktuelleAngabe!;
            StringAssert.StartsWith(text, "Ich mag Züge xxx");
            Assert.AreEqual(WerVonUnsEvaluator.MaxZeichen, text.Length);
        }
    }
}
