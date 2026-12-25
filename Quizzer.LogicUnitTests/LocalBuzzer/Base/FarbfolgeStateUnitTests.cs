using LocalBuzzer.Service.Base.States.Minispiele;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Minispiele;

namespace Quizzer.LogicUnitTests.LocalBuzzer.Base
{
    /// <summary>Farbfolge am Server (M53): dieselbe Folge fuer alle, jeder in seinem Tempo, ein Fehler beendet - geprueft wird hier.</summary>
    [TestClass]
    public class FarbfolgeStateUnitTests
    {
        private static Partypruefstand Neu()
        {
            var wurf = 0;
            return new(MinigameKind.ColorSequence, 1, dauer: 120, zufall: (_, _) => wurf++ % 4);
        }

        private static ColorSequenceClientInfo Info(Partypruefstand p, Player spieler) => p.Info<ColorSequenceClientInfo>(spieler);

        private static object Folge(params int[] farben) => new { length = farben.Length, colors = farben };

        private static readonly TimeSpan Zeigen = TimeSpan.FromSeconds(10);

        [TestMethod]
        public void EveryCorrectSequenceBringsOneMoreColorAndTheFirstMistakeEnds()
        {
            var p = Neu();
            p.Starte();
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, Info(p, p.Anna).Sequence, "Anna bekommt mehr oder weniger als ihre laufende Folge.");

            p.Uhr.Vor(Zeigen);
            Assert.AreEqual(new FarbfolgeStand(3, false), p.Gib(p.Anna, Folge(0, 1, 2)).Value);
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, Info(p, p.Anna).Sequence);
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, Info(p, p.Bert).Sequence, "Bert laeuft im Tempo von Anna.");

            p.Uhr.Vor(Zeigen);
            Assert.AreEqual(new FarbfolgeStand(3, true), p.Gib(p.Anna, Folge(0, 1, 2, 2)).Value);
            Assert.AreEqual(0, Info(p, p.Anna).Sequence.Count, "Nach dem Fehler bekommt Anna noch eine Folge.");
            Assert.IsFalse(p.Gib(p.Anna, Folge(0, 1, 2, 3)).Accepted, "Nach dem Fehler gibt es einen zweiten Versuch.");

            foreach (var s in p.Spieler.Skip(1))
                p.Gib(s, Folge(3, 3, 3));

            Assert.AreEqual(MinigamePhase.Finished, p.Spiel.Phase, "Alle fertig schliesst die Runde nicht.");
            Assert.IsTrue(Info(p, p.Anna).IsWinner);
            Assert.AreEqual(3, Info(p, p.Bert).WinnerLength);
        }

        [TestMethod]
        public void NobodyIsFasterThanTheSequenceIsShown()
        {
            var p = Neu();
            p.Starte();
            var zeigen = TimeSpan.FromMilliseconds(3 * FarbfolgeEvaluator.SchrittMs(0));

            p.Uhr.Vor(zeigen - TimeSpan.FromMilliseconds(1));
            Assert.IsFalse(p.Gib(p.Anna, Folge(0, 1, 2)).Accepted, "Schneller als gezeigt - das tippt ein Programm.");
            p.Uhr.Vor(TimeSpan.FromMilliseconds(1));
            Assert.IsTrue(p.Gib(p.Anna, Folge(0, 1, 2)).Accepted);

            // Wer sich Zeit laesst, hat damit nichts fuer die naechste Folge gutgeschrieben.
            p.Uhr.Vor(Zeigen);
            Assert.IsTrue(p.Gib(p.Bert, Folge(0, 1, 2)).Accepted);
            Assert.IsFalse(p.Gib(p.Bert, Folge(0, 1, 2, 3)).Accepted, "Die naechste Folge zaehlt ihre Zeit nicht neu.");
        }

        [TestMethod]
        public void ABrokenSubmissionIsNotAMistake()
        {
            var p = Neu();
            p.Starte();
            p.Uhr.Vor(Zeigen);
            Assert.IsFalse(p.Gib(p.Anna, new { length = 3, colors = new[] { 0, 1 } }).Accepted);
            Assert.IsFalse(p.Gib(p.Anna, Folge(0, 1, 2, 3)).Accepted, "Eine Folge, die noch nicht dran ist, zaehlt.");
            Assert.IsFalse(p.Gib(p.Anna, new { length = 3 }).Accepted);
            Assert.IsTrue(p.Gib(p.Anna, Folge(0, 1, 2)).Accepted);
        }

        [TestMethod]
        public void TheLongestPossibleSequenceEndsTheGameForThatPlayer()
        {
            var p = new Partypruefstand(MinigameKind.ColorSequence, 1, dauer: 100_000);
            p.Starte();

            for (var n = FarbfolgeEvaluator.StartLaenge; n <= FarbfolgeEvaluator.MaxLaenge; n++)
            {
                p.Uhr.Vor(TimeSpan.FromSeconds(60));
                Assert.AreEqual(new FarbfolgeStand(n, n == FarbfolgeEvaluator.MaxLaenge), p.Gib(p.Anna, Folge(new int[n])).Value);
            }
        }
    }
}
