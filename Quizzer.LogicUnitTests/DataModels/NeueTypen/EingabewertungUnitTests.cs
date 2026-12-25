using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;

namespace Quizzer.LogicUnitTests.DataModels.NeueTypen
{
    /// <summary>Wer bei „Wo ist das?" und „Freitext für alle" den Vorschlag „richtig" bekommt (M54).</summary>
    [TestClass]
    public class EingabewertungUnitTests
    {
        private static readonly Guid Anna = Guid.NewGuid();
        private static readonly Guid Ben = Guid.NewGuid();
        private static readonly Guid Cleo = Guid.NewGuid();

        [TestMethod]
        [DataRow("0.4210;0.7300", true)]
        [DataRow("0;1", true)]
        [DataRow("1.01;0.5", false)]
        [DataRow("-0.1;0.5", false)]
        [DataRow("0,4;0,7", false)]
        [DataRow("NaN;0.5", false)]
        [DataRow("0.5", false)]
        [DataRow("0.5;0.5;0.5", false)]
        [DataRow("", false)]
        public void OnlyAPlaceInsideTheImageIsRead(string text, bool gelesen)
            => Assert.AreEqual(gelesen, Bildpunkt.Lies(text) != null);

        [TestMethod]
        public void APlaceSurvivesTheWayToThePhoneAndBack()
            => Assert.AreEqual(new Bildpunkt(0.25, 0.875), Bildpunkt.Lies(new Bildpunkt(0.25, 0.875).AlsText()));

        [TestMethod]
        public void TheNearestPlaceWins()
        {
            var frage = new LocationQuestion { Ziel = new Bildpunkt(0.5, 0.5) };
            var ergebnis = Eingabewertung.Werte(frage, new Dictionary<Guid, string?> { [Anna] = "0.7;0.5", [Ben] = "0.55;0.5", [Cleo] = "quatsch" })!;

            CollectionAssert.AreEqual(new[] { Ben }, ergebnis.WinnerIds.ToArray());
            Assert.AreEqual("5 % der Bildbreite daneben", Eingabewertung.Urteilssatz(frage, ergebnis.Guesses[0]).Replace('.', ','));
            Assert.AreEqual("nicht lesbar", Eingabewertung.Urteilssatz(frage, ergebnis.Guesses.Single(g => g.PlayerId == Cleo)));
        }

        /// <summary>Im doppelt so breiten Bild ist ein Zehntel der Höhe nur halb so weit wie ein Zehntel der Breite.</summary>
        [TestMethod]
        public void TheShapeOfTheImageDecidesWhatIsNearer()
        {
            var frage = new LocationQuestion { Ziel = new Bildpunkt(0.5, 0.5) };
            var tipps = new Dictionary<Guid, string?> { [Anna] = "0.58;0.5", [Ben] = "0.5;0.6" };

            CollectionAssert.AreEqual(new[] { Anna }, Eingabewertung.Werte(frage, tipps, 1)!.WinnerIds.ToArray());
            CollectionAssert.AreEqual(new[] { Ben }, Eingabewertung.Werte(frage, tipps, 2)!.WinnerIds.ToArray());
        }

        [TestMethod]
        public void WithoutATargetNobodyWins()
        {
            var ergebnis = Eingabewertung.Werte(new LocationQuestion(), new Dictionary<Guid, string?> { [Anna] = "0.5;0.5" })!;

            Assert.IsFalse(ergebnis.HasWinner);
        }

        [TestMethod]
        public void EveryMatchingFreeTextIsRight()
        {
            var frage = new FreeTextQuestion { AcceptedAnswers = "Wolfgang Amadeus Mozart | Mozart" };
            var ergebnis = Eingabewertung.Werte(frage, new Dictionary<Guid, string?> { [Anna] = "mozart", [Ben] = "Mozrat", [Cleo] = "Haydn" })!;

            CollectionAssert.AreEquivalent(new[] { Anna, Ben }, ergebnis.WinnerIds.ToArray());
            Assert.AreEqual("Wolfgang Amadeus Mozart", Eingabewertung.Loesung(frage));
        }

        [TestMethod]
        public void OtherTypesAreNotJudged()
            => Assert.IsNull(Eingabewertung.Werte(new DefaultQuestion(), new Dictionary<Guid, string?> { [Anna] = "x" }));
    }
}
