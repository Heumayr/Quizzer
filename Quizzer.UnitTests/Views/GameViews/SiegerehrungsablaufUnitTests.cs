using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Views.GameViews.Sub;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>Die Reihenfolge der Siegerehrung: vom letzten Platz aufwärts, der Sieger zuletzt - und niemand wartet zu lange.</summary>
    [TestClass]
    public class SiegerehrungsablaufUnitTests
    {
        private static Dictionary<string, int> Ablauf(params (string Name, int Platz)[] karten)
        {
            var versatz = new Dictionary<string, int>();
            Siegerehrungsablauf.Verteile(karten, k => k.Platz, (k, ms) => versatz[k.Name] = ms);
            return versatz;
        }

        [TestMethod]
        public void TheLastPlaceComesFirstAndTheWinnerLast()
        {
            var v = Ablauf(("Anna", 1), ("Bert", 2), ("Clara", 3));

            Assert.IsTrue(v["Clara"] < v["Bert"] && v["Bert"] < v["Anna"], string.Join(", ", v));
        }

        [TestMethod]
        public void EqualPlacesAppearTogether()
        {
            var v = Ablauf(("Anna", 1), ("Bert", 1), ("Clara", 3), ("Dennis", 3), ("Emil", 5));

            Assert.AreEqual(v["Anna"], v["Bert"]);
            Assert.AreEqual(v["Clara"], v["Dennis"]);
            Assert.IsTrue(v["Emil"] < v["Clara"]);
        }

        [TestMethod]
        [DataRow(1)]
        [DataRow(4)]
        [DataRow(30)]
        public void NobodyWaitsLongForTheWinner(int spieler)
        {
            var v = Ablauf(Enumerable.Range(1, spieler).Select(i => ($"S{i}", i)).ToArray());

            Assert.AreEqual(v.Values.Max(), v["S1"]);
            Assert.IsTrue(v["S1"] <= 4500, $"{v["S1"]} ms bis zum Sieger.");
        }

        [TestMethod]
        public void OnlyWinnersStartWithoutWaitingForOthers()
        {
            var v = Ablauf(("Anna", 1), ("Bert", 1));

            Assert.IsTrue(v["Anna"] < 1500 && v["Anna"] == v["Bert"]);
        }
    }
}
