using Quizzer.DataModels.Questions;

namespace Quizzer.LogicUnitTests.DataModels.NeueTypen
{
    /// <summary>Wann eine getippte Antwort als dieselbe gilt (M54) - und ebenso wichtig: wann nicht.</summary>
    [TestClass]
    public class AntwortvergleichUnitTests
    {
        [TestMethod]
        [DataRow("wien", "Wien")]
        [DataRow(" WIEN! ", "Wien")]
        [DataRow("Muenchen", "München")]
        [DataRow("Strasse", "Straße")]
        [DataRow("Beyonce", "Beyoncé")]
        [DataRow("Zugspitze", "Die Zugspitze")]
        [DataRow("AC DC", "AC/DC")]
        [DataRow("Shakespere", "Shakespeare")]
        [DataRow("Freidrich", "Friedrich")]
        [DataRow("Mozrat", "Mozart")]
        public void AnswersThatMeanTheSameMatch(string antwort, string soll)
            => Assert.IsTrue(Antwortvergleich.Passt(antwort, soll), $"„{antwort}“ sollte als „{soll}“ gelten.");

        [TestMethod]
        [DataRow("", "Wien")]
        [DataRow("!!", "Wien")]
        [DataRow(null, "Wien")]
        [DataRow("Irak", "Iran")]
        [DataRow("Maus", "Haus")]
        [DataRow("1998", "1989")]
        [DataRow("Apollo 13", "Apollo 11")]
        [DataRow("Rom", "Roma")]
        [DataRow("Salzburg", "Augsburg")]
        [DataRow("die", "Die Ärzte")]
        public void AnswersThatMeanSomethingElseDoNotMatch(string? antwort, string soll)
            => Assert.IsFalse(Antwortvergleich.Passt(antwort, soll), $"„{antwort}“ darf nicht als „{soll}“ gelten.");

        [TestMethod]
        public void TheClosestEntryWinsAndATieFindsNone()
        {
            var liste = Begriffsliste.Lies("Slowakei\nSlowenien\nUSA | Vereinigte Staaten");

            Assert.AreEqual("Slowenien", Antwortvergleich.Finde("slovenien", liste)?.Name);
            Assert.AreEqual("USA", Antwortvergleich.Finde("vereinigte staten", liste)?.Name, "Die weitere Schreibweise zählt.");
            Assert.IsNull(Antwortvergleich.Finde("Schweiz", liste));

            // Gleich weit von beiden: hier entscheidet die Spielleitung.
            Assert.IsNull(Antwortvergleich.Finde("Hanna", Begriffsliste.Lies("Hannah\nHanne\nHanni")));
        }

        [TestMethod]
        public void TheListIgnoresBlankLinesAndNamesDuplicates()
        {
            var liste = Begriffsliste.Lies("Berlin\r\n\r\n | \nHamburg | HH\nberlin");

            CollectionAssert.AreEqual(new[] { "Berlin", "Hamburg", "berlin" }, liste.Select(b => b.Name).ToArray());
            CollectionAssert.AreEqual(new[] { "HH" }, liste[1].Schreibweisen.ToArray());
            CollectionAssert.AreEqual(new[] { "berlin" }, Begriffsliste.Doppelte(liste).ToArray());
        }
    }
}
