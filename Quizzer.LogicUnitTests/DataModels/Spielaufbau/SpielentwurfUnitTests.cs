using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions.Spielaufbau;
using Quizzer.DataModels.Transfer.Ki;

namespace Quizzer.LogicUnitTests.DataModels.Spielaufbau
{
    /// <summary>Der Assistent baut ein ganzes Spiel, und die KI wird für die Lücken gefragt - beides ohne Datenbank und Netz.</summary>
    [TestClass]
    public class SpielentwurfUnitTests
    {
        private static readonly Category Musik = new() { Id = Guid.NewGuid(), Designation = "Musik" };
        private static readonly Category Film = new() { Id = Guid.NewGuid(), Designation = "Film" };

        private static DefaultQuestion Frage(Category kategorie, int punkte)
            => new() { Id = Guid.NewGuid(), CategoryId = kategorie.Id, Points = punkte, Designation = $"{kategorie.Designation} {punkte}" };

        private static Fragenbestand Bestand(params QuestionBase[] fragen) => new(fragen, [Film, Musik], new HashSet<Guid>());

        [TestMethod]
        public void EachCategoryBecomesAColumnInTheChosenOrder()
        {
            var ergebnis = Spielentwurf.Baue(new("Silvester ", 2, [Musik, Film]),
                Bestand(Frage(Film, 100), Frage(Film, 200), Frage(Musik, 300), Frage(Musik, 100)));

            var spiel = ergebnis.Spiel;
            Assert.AreEqual(("Silvester", 2, 2), (spiel.Designation, spiel.Width, spiel.Height));
            CollectionAssert.AreEqual(new[] { "Musik", "Film" }, spiel.Columns.OrderBy(h => h.Index).Select(h => h.Designation).ToList());
            CollectionAssert.AreEqual(new[] { "Musik 100", "Film 100", "Musik 300", "Film 200" },
                spiel.GameGridCoordinates.OrderBy(c => c.Y).ThenBy(c => c.X).Select(c => c.QuestionBase!.Designation).ToList());
            Assert.IsTrue(spiel.GameGridCoordinates.All(c => c.CurrentPoints > 0), "Eine belegte Zelle ist nichts wert.");
            Assert.AreEqual(4, ergebnis.Belegt);
        }

        [TestMethod]
        public void MissingQuestionsLeaveCellsEmptyAndAreNamed()
        {
            var ergebnis = Spielentwurf.Baue(new("Abend", 3, [Musik]), Bestand(Frage(Musik, 100)));

            Assert.AreEqual(1, ergebnis.Belegt);
            Assert.AreEqual(3, ergebnis.Spiel.GameGridCoordinates.Count);
            StringAssert.Contains(ergebnis.Hinweise.Single(), "1 von 3");
        }

        [TestMethod]
        public void ImpossibleOrdersAreRefusedWithAReason()
        {
            Assert.IsNotNull(Spielentwurf.Problem(new(" ", 5, [Musik])));
            Assert.IsNotNull(Spielentwurf.Problem(new("Abend", 0, [Musik])));
            Assert.IsNotNull(Spielentwurf.Problem(new("Abend", 31, [Musik])));
            Assert.IsNotNull(Spielentwurf.Problem(new("Abend", 5, [])));
            Assert.IsNull(Spielentwurf.Problem(new("Abend", 5, [Musik])));
        }

        private static Game Leer(int zeilen, params string[] koepfe)
        {
            var spiel = new Game { Id = Guid.NewGuid(), Width = koepfe.Length, Height = zeilen };

            for (var x = 0; x < koepfe.Length; x++)
            {
                spiel.Headers.Add(new Header { HeaderType = HeaderType.Column, Index = x + 1, Designation = koepfe[x] });

                for (var y = 0; y < zeilen; y++)
                    spiel.GameGridCoordinates.Add(new GameGridCoordinate { Id = Guid.NewGuid(), X = x, Y = y });
            }

            return spiel;
        }

        [TestMethod]
        public void OnlyNamedColumnsWithGapsArePlanned()
        {
            var spiel = Leer(2, "Musik", "2", "Vulkane", "Film");

            foreach (var zelle in spiel.GameGridCoordinates.Where(c => c.X == 3))
                zelle.QuestionBaseId = Guid.NewGuid();

            var plan = KiLuecken.Plane(spiel, [Musik, Film]);

            CollectionAssert.AreEqual(new[] { "Musik", "Vulkane" }, plan.Spalten.Select(s => s.Thema).ToList());
            Assert.AreEqual(Musik.Id, plan.Spalten[0].KategorieId);
            Assert.IsNull(plan.Spalten[1].KategorieId, "„Vulkane“ gibt es noch nicht als Kategorie.");
            StringAssert.Contains(plan.Hinweise.Single(), "Spalte 2");
        }

        [TestMethod]
        public void PointsRiseFromTheTopRowToTheBottomRow()
        {
            var spiel = Leer(5, "Musik");

            CollectionAssert.AreEqual(new[] { 100, 200, 300, 400, 500 },
                spiel.GameGridCoordinates.Select(z => KiLuecken.Zielpunkte(spiel, z)).ToList());
        }

        [TestMethod]
        public void AGapIsWorthAsMuchAsItsNeighbours()
        {
            var spiel = Leer(3, "Musik", "Film");
            var auftrag = KiLuecken.Auftrag(spiel, KiLuecken.Plane(spiel, []).Spalten, bilder: false, " lustig ");
            CollectionAssert.AreEqual(new[] { "Musik", "Film" }, auftrag.Themen.Select(t => t.Titel).ToList());
            Assert.AreEqual((false, "lustig", 3), (auftrag.Bilder, auftrag.Wuensche, auftrag.Reihen));

            var mitte = spiel.GameGridCoordinates.Single(c => c is { X: 1, Y: 1 });
            var allein = KiLuecken.Zellenplan(spiel, auftrag, "Film", mitte);
            Assert.AreEqual((2, 300), (allein.Reihe.Nummer, allein.Reihe.Punkte));
            Assert.AreNotEqual(QuestionType.Reveal, allein.Reihe.Typ);

            var nachbar = Frage(Musik, 250);
            nachbar.Difficulty = Difficulty.Level7;
            spiel.GameGridCoordinates.Single(c => c is { X: 0, Y: 1 }).QuestionBase = nachbar;

            var plan = KiLuecken.Zellenplan(spiel, auftrag, "Film", mitte);
            Assert.AreEqual((250, (int)Difficulty.Level7), (plan.Reihe.Punkte, plan.Reihe.Schwierigkeit));
        }
    }
}
