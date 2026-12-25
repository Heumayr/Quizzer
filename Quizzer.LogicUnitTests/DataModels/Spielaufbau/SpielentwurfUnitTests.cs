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
        public void ARequestNeverExceedsWhatTheServerAccepts()
        {
            var spiel = Leer(12, "Musik");
            var spalte = KiLuecken.Plane(spiel, [Musik]).Spalten.Single();
            var viele = Enumerable.Range(0, 200).Select(i => $"Eine schon vorhandene Frage Nummer {i}");

            var anfragen = KiLuecken.Portionen(spalte).Select(p => KiLuecken.Anfrage(spiel, spalte.Thema, p, viele)).ToList();

            Assert.AreEqual(KiLuecken.Aufrufe(spalte), anfragen.Count);
            CollectionAssert.AreEqual(new[] { 5, 5, 2 }, anfragen.Select(a => a.Anzahl).ToList());
            Assert.IsTrue(anfragen.All(a => a.Anzahl <= KiEntwurfAnfrage.MaxAnzahl && a.Wuensche!.Length <= KiLuecken.MaxWuenscheZeichen));
            StringAssert.Contains(anfragen[0].Wuensche!, "Nummer 0;");
        }

        [TestMethod]
        public void PointsRiseFromTheTopRowToTheBottomRow()
        {
            var spiel = Leer(5, "Musik");

            CollectionAssert.AreEqual(new[] { 100, 200, 300, 400, 500 },
                spiel.GameGridCoordinates.Select(z => KiLuecken.Zielpunkte(spiel, z)).ToList());
        }

        [TestMethod]
        public void DraftsAreOrderedFromEasyToHard()
        {
            var zellen = Leer(3, "Musik").GameGridCoordinates;

            var belegung = KiLuecken.Ordne(zellen, [Frage(Musik, 500), Frage(Musik, 100)]);

            CollectionAssert.AreEqual(new[] { (0, 100), (1, 500) }, belegung.Select(b => (b.Zelle.Y, b.Frage.Points)).ToList());
        }
    }
}
