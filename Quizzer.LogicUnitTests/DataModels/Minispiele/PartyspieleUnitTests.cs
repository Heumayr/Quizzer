using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions.Minispiele;

namespace Quizzer.LogicUnitTests.DataModels.Minispiele
{
    /// <summary>Die Wertung der Partyspiele (M53) ohne Server und ohne WPF.</summary>
    [TestClass]
    public class PartyspieleUnitTests
    {
        private static readonly Guid Anna = Guid.NewGuid();
        private static readonly Guid Bert = Guid.NewGuid();
        private static readonly Guid Carl = Guid.NewGuid();
        private static readonly Guid Dora = Guid.NewGuid();

        private static readonly Kontostaende Konten = new(new Dictionary<Guid, int>(), true);

        private static string Name(Guid id) => id == Anna ? "Anna" : id == Bert ? "Bert" : id == Carl ? "Carl" : "Dora";

        // --- Hochstapler ---

        [TestMethod]
        [DataRow("AAB", true, DisplayName = "Die Mehrheit gegen ihn")]
        [DataRow("AABB", false, DisplayName = "Gleichstand rettet ihn")]
        [DataRow("BBA", false, DisplayName = "Die Mehrheit gegen einen anderen")]
        [DataRow("", false, DisplayName = "Keine Stimme")]
        public void TheImpostorIsCaughtOnlyWithTheMostVotesAlone(string stimmen, bool entlarvt)
        {
            var wahl = stimmen.ToDictionary(_ => Guid.NewGuid(), s => s == 'A' ? Anna : Bert);
            var runde = new HochstaplerRunde(Anna, "Leuchtturm", wahl);
            Assert.AreEqual(entlarvt, runde.Entlarvt);

            var punkte = HochstaplerEvaluator.Werte(runde, 200, Konten).Vorschlaege;
            Assert.AreEqual(wahl.Count > 0 && !entlarvt, punkte.ContainsKey(Anna), "Der Hochstapler bekommt die Punkte im falschen Fall.");
            Assert.AreEqual(stimmen.Count(s => s == 'A'), punkte.Keys.Count(id => id != Anna), "Nicht jeder, der ihn erkannt hat, bekommt Punkte.");
            Assert.IsTrue(punkte.Values.All(v => v.Punkte == 200));
        }

        [TestMethod]
        public void TheResolutionNamesWhoSuspectedWhom()
        {
            var runde = new HochstaplerRunde(Anna, "Leuchtturm", new Dictionary<Guid, Guid> { [Bert] = Anna, [Carl] = Anna, [Anna] = Bert });
            CollectionAssert.AreEqual(new[] { "Anna – 2 Stimmen: Bert, Carl", "Bert – 1 Stimme: Anna" }, HochstaplerEvaluator.Aufloesung(runde, Name).ToList());
        }

        // --- Wer von uns? ---

        [TestMethod]
        public void RecognisingAndStayingUnrecognisedBothBringThePot()
        {
            var runden = new WerVonUnsRunde[]
            {
                new(Anna, new Dictionary<Guid, Guid> { [Anna] = Bert, [Bert] = Anna, [Carl] = Bert }),
                new(Bert, new Dictionary<Guid, Guid> { [Anna] = Carl, [Bert] = Anna, [Carl] = Anna }),
            };

            var ergebnis = WerVonUnsEvaluator.Werte(runden, 4, 200, Konten);
            Assert.AreEqual(50, ergebnis.Topf);
            Assert.AreEqual(100, ergebnis.Vorschlaege[Bert].Punkte, "Bert hat Anna erkannt und blieb selbst unerkannt.");
            Assert.IsFalse(ergebnis.Vorschlaege.ContainsKey(Anna), "Annas Tipp auf Bert in der eigenen Runde zaehlt.");
            Assert.IsFalse(ergebnis.Vorschlaege.ContainsKey(Carl));
            Assert.AreEqual("1 erkannt, selbst unerkannt", WerVonUnsEvaluator.Describe(ergebnis, Bert));
        }

        /// <summary>Raet niemand (alle Telefone weg), ist „unerkannt“ keine Leistung.</summary>
        [TestMethod]
        public void WithoutAnyGuessNobodyStayedUnrecognised()
            => Assert.AreEqual(0, WerVonUnsEvaluator.Werte([new(Anna, new Dictionary<Guid, Guid> { [Anna] = Bert })], 1, 200, Konten).Vorschlaege.Count);

        // --- Hoeher oder tiefer ---

        [TestMethod]
        [DataRow("Eiffelturm = 330 m", "Eiffelturm", 330.0, "330 m")]
        [DataRow("Mount Everest = 8.849 m", "Mount Everest", 8849.0, "8.849 m")]
        [DataRow("Pi=3,14", "Pi", 3.14, "3,14")]
        [DataRow("Mondlandung = 1969", "Mondlandung", 1969.0, "1969")]
        [DataRow("Kältepol = -89,2 °C", "Kältepol", -89.2, "-89,2 °C")]
        [DataRow("E = mc² = 5", "E = mc²", 5.0, "5")]
        [DataRow("Export = 1.234.567,5 €", "Export", 1234567.5, "1.234.567,5 €")]
        public void AReadableLineBecomesAValue(string zeile, string name, double zahl, string anzeige)
            => Assert.AreEqual(new VergleichsWert(name, (decimal)zahl, anzeige), HoeherTieferWerte.Lies(zeile));

        [TestMethod]
        [DataRow("Eiffelturm")]
        [DataRow("Eiffelturm = hoch")]
        [DataRow("= 330")]
        [DataRow("Pi = 3.14", DisplayName = "Ein Punkt vor zwei Stellen ist kein Tausendertrenner")]
        [DataRow("Zahl = 1.23.456")]
        [DataRow("Zahl = 1,2,3")]
        [DataRow(null)]
        public void AnUnreadableLineDoesNotCount(string? zeile) => Assert.IsFalse(HoeherTieferWerte.Lesbar(zeile));

        [TestMethod]
        public void WhoeverGetsFurthestTakesTheFieldAndTiesShareTheWin()
        {
            static Dictionary<Guid, bool> R(params (Guid, bool)[] w) => w.ToDictionary(x => x.Item1, x => x.Item2);
            Dictionary<Guid, bool>[] runden = [R((Anna, true), (Bert, true), (Carl, false)), R((Anna, false), (Bert, false))];

            var ergebnis = HoeherTieferEvaluator.Werte(runden, [Anna, Bert, Carl, Dora], 200, Konten);
            CollectionAssert.AreEquivalent(new[] { Anna, Bert }, ergebnis.Gewinner.ToList());
            Assert.AreEqual(200, ergebnis.Vorschlaege[Bert].Punkte);
            Assert.AreEqual("raus in Runde 2", HoeherTieferEvaluator.Describe(ergebnis, Anna));
            Assert.AreEqual("raus in Runde 1", HoeherTieferEvaluator.Describe(ergebnis, Dora));

            var alleRaus = HoeherTieferEvaluator.Werte([R((Anna, false))], [Anna, Bert], 200, Konten);
            Assert.AreEqual(0, alleRaus.Gewinner.Count, "Wer keine Runde schafft, gewinnt.");
        }

        // --- Farbfolge ---

        [TestMethod]
        public void TheLongestSequenceWinsAndNoneIsNoWin()
        {
            var ergebnis = FarbfolgeEvaluator.Werte(
                new Dictionary<Guid, FarbfolgeStand> { [Anna] = new(5, true), [Bert] = new(5, false), [Carl] = new(4, true), [Dora] = new(0, true) }, 200, Konten);

            CollectionAssert.AreEquivalent(new[] { Anna, Bert }, ergebnis.Vorschlaege.Keys.ToList());
            CollectionAssert.AreEquivalent(new[] { Anna, Bert, Carl }, Messwerte.Farbfolge(ergebnis).Keys.ToList(), "Ohne Folge gibt es keinen Messwert.");
            Assert.AreEqual(0, FarbfolgeEvaluator.Gewinner(new Dictionary<Guid, FarbfolgeStand> { [Anna] = new(0, true) }).Count);
        }

        // --- Montagsmaler ---

        [TestMethod]
        public void ThePictureTakesOnlyValidMovesAndTheErklaerbaerWordsFit()
        {
            var bild = new MalerBild();
            static MalerZug Strich(int nr, int farbe, int staerke, params int[] p) => new(MalerSchritt.Strich, new(nr, farbe, staerke, p));

            Assert.IsTrue(bild.Wende(Strich(1, 0, 0, 0, 0)));
            Assert.IsTrue(bild.Wende(Strich(1, 0, 0, MalerBild.Breite, MalerBild.Hoehe)), "Die Ecke gehoert zum Blatt.");
            Assert.AreEqual(1, bild.Anzahl, "Dieselbe Nummer beginnt einen neuen Strich.");

            foreach (var kaputt in new[]
            {
                Strich(2, 0, 0), Strich(2, 0, 0, 1), Strich(2, 0, 0, MalerBild.Breite + 1, 0), Strich(2, 0, 0, 0, MalerBild.Hoehe + 1), Strich(2, 0, 0, -1, 0),
                Strich(2, MalerBild.Farben.Count, 0, 1, 1), Strich(2, 0, MalerBild.Staerken.Count, 1, 1), Strich(0, 0, 0, 1, 1),
                Strich(2, 0, 0, new int[MalerBild.MaxZahlenJeZug + 2]),
            })
                Assert.IsFalse(bild.Wende(kaputt), $"Angenommen: {kaputt.Strich}");

            Assert.IsTrue(bild.Wende(Strich(2, 0, 0, 1, 1)));
            Assert.IsTrue(bild.Wende(new(MalerSchritt.Zurueck)));
            Assert.IsFalse(bild.Wende(Strich(2, 0, 0, 1, 1)), "Ein zurueckgenommener Strich kommt mit seiner alten Nummer wieder.");
            Assert.IsTrue(bild.Wende(new(MalerSchritt.Leeren)));
            Assert.IsFalse(bild.Wende(new(MalerSchritt.Zurueck)), "Auf leerem Blatt gibt es nichts zurueckzunehmen.");

            var ergebnis = ErklaerbaerEvaluator.Werte([new(Anna, Bert)], 1, 100, Konten, BegriffsspielWorte.Montagsmaler);
            StringAssert.StartsWith(ergebnis.Vorschlaege[Bert].Grund, "Montagsmaler:");
            Assert.IsFalse(ergebnis.Vorschlaege[Anna].Grund.Contains("erklärt"), ergebnis.Vorschlaege[Anna].Grund);
        }

        // --- Profile ---

        [TestMethod]
        public void TheNumberOfRoundsFollowsPlayersAndReadableLines()
        {
            static MinigameQuestion Frage(MinigameKind art, params string[] zeilen)
            {
                var frage = new MinigameQuestion();
                MinigameProfiles.For(art).ApplyDefaults(frage);
                frage.Steps = [.. zeilen.Select((z, i) => new QuestionStepResource { Id = Guid.NewGuid(), SequenceNumber = i, StepText = z })];
                return frage;
            }

            int Runden(MinigameKind art, int spieler, params string[] zeilen) => MinigameProfiles.For(art).RoundsOf(Frage(art, zeilen), spieler);

            Assert.AreEqual(6, Runden(MinigameKind.WhoAmongUs, 5), "Eine Runde zum Schreiben, je Mitspieler eine zum Raten.");
            Assert.AreEqual(3, Runden(MinigameKind.HigherLower, 5, "a = 1", "b = 2", "kaputt", "c = 3", "d = 4"));
            Assert.AreEqual(MinigameProfile.MaxRounds, Runden(MinigameKind.HigherLower, 5, [.. Enumerable.Range(1, 30).Select(i => $"x = {i}")]));
            Assert.AreEqual(2, Runden(MinigameKind.Impostor, 5, "a"));
            Assert.AreEqual(2, Runden(MinigameKind.Bluff, 5, "a"));
            Assert.AreEqual(1, Runden(MinigameKind.ColorSequence, 5));
            Assert.AreEqual(3, Runden(MinigameKind.Drawing, 5));
        }
    }
}
