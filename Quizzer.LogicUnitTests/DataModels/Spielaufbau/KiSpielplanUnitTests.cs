using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions.Spielaufbau;
using Quizzer.DataModels.Transfer.Ki;

namespace Quizzer.LogicUnitTests.DataModels.Spielaufbau
{
    /// <summary>M80: von Themen und Reihenzahl zu den Anfragen an die KI und zum Spiel.</summary>
    [TestClass]
    public class KiSpielplanUnitTests
    {
        private static KiSpielauftrag Auftrag(int themen = 5, int reihen = 5)
            => new("Quizabend", Enumerable.Range(1, themen).Select(i => new KiSpielthema($"Thema {i}")).ToList(), reihen);

        [TestMethod]
        [DataRow("Musik\r\nSport\r\n\r\n sport \nFilme", "Musik|Sport|Filme")]
        [DataRow("Musik, Sport; Filme", "Musik|Sport|Filme")]
        [DataRow("- Musik\n* Sport\n• Filme", "Musik|Sport|Filme")]
        [DataRow("1. Musik\n2) Sport\n10. Filme", "Musik|Sport|Filme")]
        [DataRow("90er\n1. FC Köln", "90er|1. FC Köln")]
        [DataRow("Rock, Pop und Schlager\nSport", "Rock, Pop und Schlager|Sport")]
        [DataRow("  \n ", "")]
        [DataRow(null, "")]
        public void EveryLineIsATheme(string? text, string erwartet)
            => Assert.AreEqual(erwartet, string.Join('|', KiSpielthemen.Lies(text).Select(t => t.Titel)));

        [TestMethod]
        public void WhatFollowsAColonIsForTheAiOnly()
        {
            var thema = KiSpielthemen.Lies("Österreich: eher Geschichte, keine Berge").Single();
            Assert.AreEqual(("Österreich", "eher Geschichte, keine Berge"), (thema.Titel, thema.Hinweis));

            var auftrag = Auftrag() with { Themen = [thema, new KiSpielthema("Musik")], Wuensche = " für Kinder " };
            var anfrage = KiSpielplan.Anfrage(auftrag, [.. KiSpielplan.Plane(auftrag).Where(z => z.X == 0)], ["Ortler", " ", "Ortler"]);

            Assert.AreEqual("Österreich: eher Geschichte, keine Berge", anfrage.Thema);
            Assert.AreEqual("für Kinder", anfrage.Wuensche);
            CollectionAssert.AreEqual(new[] { "Musik" }, anfrage.Spielfeld!.AndereThemen);
            CollectionAssert.AreEqual(new[] { "Ortler" }, anfrage.Spielfeld.Vorhanden);
        }

        [TestMethod]
        [DataRow("", 5)]
        [DataRow("Filme, Musik", 3)]
        [DataRow("a\nb\nc\nd\ne\nf", 1)]
        public void SuggestionsFillUpToTheUsualWidth(string text, int anzahl)
        {
            var anfrage = KiSpielthemen.Anfrage(new KiSpielauftrag("Abend", KiSpielthemen.Lies(text), 5) { Wuensche = " Geburtstag " });

            Assert.AreEqual((KiHilfeArt.Themen, anzahl, "Geburtstag"), (anfrage.Art, anfrage.Anzahl, anfrage.Anweisung));
            Assert.AreEqual(text.Contains("Musik"), anfrage.Stand.Contains("Musik"));
        }

        [TestMethod]
        public void SuggestionsAreAddedBelowWhatIsAlreadyThere()
        {
            var text = KiSpielthemen.Ergaenze("Filme, Musik", [
                new KiThema { Name = "musik", Beschreibung = "schon da" },
                new KiThema { Name = "Essen: rund um die Welt", Beschreibung = "Gerichte\nund Zutaten" },
                new KiThema { Name = " " }]);

            Assert.AreEqual("Filme|Musik|Essen – rund um die Welt: Gerichte und Zutaten", text.ReplaceLineEndings("|"));
            Assert.AreEqual(3, KiSpielthemen.Lies(text).Count);
            Assert.AreEqual(KiSpielplan.MaxThemen, KiSpielthemen.Lies(KiSpielthemen.Ergaenze(text, Enumerable.Range(0, 20).Select(n => new KiThema { Name = $"T{n}" }))).Count);
        }

        [TestMethod]
        public void PointsAndDifficultyRiseDownwards()
        {
            var plan = KiSpielplan.Plane(Auftrag(themen: 1) with { Punkteschritt = 50 });

            CollectionAssert.AreEqual(new[] { 50, 100, 150, 200, 250 }, plan.Select(z => z.Reihe.Punkte).ToArray());
            CollectionAssert.AreEqual(new[] { 1, 3, 5, 6, 8 }, plan.Select(z => z.Reihe.Schwierigkeit).ToArray());

            var schwer = KiSpielplan.Plane(Auftrag(themen: 1) with { Niveau = KiNiveau.Schwer });
            Assert.AreEqual((4, 10), (schwer[0].Reihe.Schwierigkeit, schwer[^1].Reihe.Schwierigkeit));
        }

        /// <summary>Keine Spalte und keine Reihe besteht aus einem einzigen Fragetyp, und keiner überwiegt stark.</summary>
        [TestMethod]
        [DataRow(5, 5)]
        [DataRow(6, 5)]
        [DataRow(4, 6)]
        [DataRow(12, 10)]
        public void TheTypesAlternateInColumnsAndRows(int themen, int reihen)
        {
            var plan = KiSpielplan.Plane(Auftrag(themen, reihen));

            Assert.AreEqual(themen * reihen, plan.Count);
            Assert.IsTrue(plan.GroupBy(z => z.X).All(s => s.Select(z => z.Reihe.Typ).Distinct().Count() >= 4), "Eine Spalte ist eintönig.");
            Assert.IsTrue(plan.GroupBy(z => z.Y).All(r => r.Select(z => z.Reihe.Typ).Distinct().Count() >= 3), "Eine Reihe ist eintönig.");
            Assert.IsTrue(plan.GroupBy(z => z.Reihe.Typ).Max(g => g.Count()) <= plan.Count / 3, "Ein Typ überwiegt.");
            Assert.IsTrue(plan.All(z => KiSpielplan.Vorgabetypen.Contains(z.Reihe.Typ!.Value)));
        }

        [TestMethod]
        [DataRow(1)]
        [DataRow(2)]
        [DataRow(3)]
        public void AFewTypesAreEnough(int anzahl)
        {
            QuestionType[] typen = [QuestionType.Default, QuestionType.MultipleChoice, QuestionType.Appreciate];
            var plan = KiSpielplan.Plane(Auftrag() with { Typen = typen[..anzahl] });

            Assert.AreEqual(anzahl, plan.Select(z => z.Reihe.Typ).Distinct().Count());
        }

        [TestMethod]
        public void WithoutPicturesThereIsNoRevealQuestion()
        {
            var ohne = Auftrag() with { Bilder = false };
            Assert.IsFalse(KiSpielplan.Plane(ohne).Any(z => z.Reihe.Typ == QuestionType.Reveal));

            Assert.IsNull(KiSpielplan.Problem(Auftrag() with { Typen = [QuestionType.Reveal] }));
            StringAssert.Contains(KiSpielplan.Problem(ohne with { Typen = [QuestionType.Reveal] }), "Bildersuche");

            // Nachgefordert wird ohne Bildfragen, auch wo eine vorgesehen war.
            var mit = Auftrag();
            var zelle = KiSpielplan.Plane(mit).First(z => z.Reihe.Typ == QuestionType.Reveal);
            var anfrage = KiSpielplan.Anfrage(mit, [zelle], [], ohneBildfragen: true);
            Assert.IsNull(anfrage.Spielfeld!.Reihen.Single().Typ);
            CollectionAssert.DoesNotContain(anfrage.Spielfeld.Typen, QuestionType.Reveal);
            StringAssert.Contains(anfrage.Wuensche, "ohne Bild");
        }

        [TestMethod]
        public void NonsenseIsNamed()
        {
            Assert.IsNull(KiSpielplan.Problem(Auftrag()));
            StringAssert.Contains(KiSpielplan.Problem(Auftrag() with { Name = " " }), "Namen");
            StringAssert.Contains(KiSpielplan.Problem(Auftrag(themen: 0)), "Thema");
            StringAssert.Contains(KiSpielplan.Problem(Auftrag(themen: 13)), "12");
            StringAssert.Contains(KiSpielplan.Problem(Auftrag(reihen: 0)), "Reihen");
            StringAssert.Contains(KiSpielplan.Problem(Auftrag(reihen: 11)), "10");
            StringAssert.Contains(KiSpielplan.Problem(Auftrag() with { Punkteschritt = 0 }), "Punkte");
            StringAssert.Contains(KiSpielplan.Problem(Auftrag() with { Typen = [] }), "Fragetyp");
            StringAssert.Contains(KiSpielplan.Problem(Auftrag() with { Wuensche = new string('x', 501) }), "zu lang");
        }

        [TestMethod]
        [DataRow(1, "1")]
        [DataRow(5, "5")]
        [DataRow(6, "3,3")]
        [DataRow(7, "4,3")]
        [DataRow(10, "5,5")]
        [DataRow(0, "")]
        public void AColumnIsAskedInEvenPortions(int zellen, string erwartet)
        {
            var portionen = KiSpielplan.Portionen(Enumerable.Range(0, zellen).ToList()).Select(p => p.Length).ToList();

            Assert.AreEqual(erwartet, string.Join(',', portionen));
            Assert.AreEqual(portionen.Count, KiSpielplan.Aufrufe(zellen));
            Assert.IsTrue(portionen.All(p => p <= KiEntwurfAnfrage.MaxAnzahl));
        }

        [TestMethod]
        public void ADraftGoesToTheRowItNamesAndTheRestFillsUp()
        {
            var zellen = KiSpielplan.Plane(Auftrag(themen: 1, reihen: 4));
            KiFrageEntwurf E(string text, int reihe) => new() { Fragetext = text, Reihe = reihe, Punkte = 999, Schwierigkeit = 9 };

            var paare = KiSpielplan.Ordne(zellen, [E("ohne", 0), E("drei", 3), E("doppelt", 3), E("eins", 1)]);

            CollectionAssert.AreEquivalent(new[] { (1, "eins"), (2, "ohne"), (3, "drei"), (4, "doppelt") },
                paare.Select(p => (p.Zelle.Reihe.Nummer, p.Entwurf.Fragetext)).ToArray());
            Assert.IsTrue(paare.All(p => p.Entwurf.Punkte == p.Zelle.Reihe.Punkte && p.Entwurf.Schwierigkeit == p.Zelle.Reihe.Schwierigkeit));
        }

        [TestMethod]
        public void TheBoardShowsExactlyTheOrderedPoints()
        {
            var auftrag = Auftrag(themen: 2, reihen: 2);
            var plan = KiSpielplan.Plane(auftrag);
            var fragen = plan.Skip(1).Select(z => (z, (Quizzer.DataModels.Models.QuestionBase)new DefaultQuestion
            {
                Id = Guid.NewGuid(), Points = 700, MinusPoints = z.X == 0 ? 0 : 350, Difficulty = Difficulty.Level8,
            })).ToList();

            var spiel = KiSpielplan.Spiel(auftrag, fragen);

            Assert.AreEqual((2, 2, 4, 3), (spiel.Width, spiel.Height, spiel.GameGridCoordinates.Count, spiel.SpielbareZellen.Count()));
            CollectionAssert.AreEqual(new[] { "Thema 1", "Thema 2" }, spiel.Columns.OrderBy(h => h.Index).Select(h => h.Designation).ToArray());
            CollectionAssert.AreEquivalent(new[] { (0, 1, 200, 0), (1, 0, 100, 50), (1, 1, 200, 100) },
                spiel.SpielbareZellen.Select(c => (c.X, c.Y, c.CurrentPoints, c.CurrentMinusPoints)).ToArray());
        }
    }
}
