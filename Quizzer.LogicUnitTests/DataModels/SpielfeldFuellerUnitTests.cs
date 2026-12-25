using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Helpers;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions;

namespace Quizzer.LogicUnitTests.DataModels
{
    /// <summary>M32: leere Zellen mit passenden Fragen füllen - Kategorie je Spalte, leicht oben, schwer unten.</summary>
    [TestClass]
    public class SpielfeldFuellerUnitTests
    {
        private static readonly Category Erdkunde = new() { Id = Guid.NewGuid(), Designation = "Erdkunde" };
        private static readonly Category Musik = new() { Id = Guid.NewGuid(), Designation = "Musik" };

        private static Game Feld(int breite, int hoehe, params string[] koepfe)
        {
            var spiel = new Game { Id = Guid.NewGuid(), Width = breite, Height = hoehe };

            for (var x = 0; x < breite; x++)
                for (var y = 0; y < hoehe; y++)
                    spiel.GameGridCoordinates.Add(new GameGridCoordinate { Id = Guid.NewGuid(), X = x, Y = y, GameId = spiel.Id });

            // Kopfzeilen zählen ab 1, wie der Rasterabgleich sie anlegt.
            for (var i = 0; i < koepfe.Length; i++)
                spiel.Headers.Add(new Header { Id = Guid.NewGuid(), HeaderType = HeaderType.Column, Index = i + 1, Designation = koepfe[i] });

            return spiel;
        }

        private static QuestionBase Gespielt(QuestionBase frage, int oft)
        {
            frage.Statistik = new(oft, 4 * oft, 2 * oft, 0);
            return frage;
        }

        private static QuestionBase Frage(Category k, int punkte, bool ungeprueft = false)
        {
            var q = Factory.CreateNewQuestion(QuestionType.Default);
            q.Id = Guid.NewGuid();
            q.CategoryId = k.Id;
            q.Points = punkte;
            q.Designation = $"{k.Designation} {punkte}";
            q.KiUngeprueft = ungeprueft;
            return q;
        }

        [TestMethod]
        public void AColumnTakesItsCategoryFromTheHeaderAndCheapQuestionsGoOnTop()
        {
            var spiel = Feld(1, 3, "erdkunde");
            var fragen = new[] { Frage(Erdkunde, 300), Frage(Erdkunde, 100), Frage(Erdkunde, 200), Frage(Musik, 100) };

            var ergebnis = SpielfeldFueller.Vorschlag(spiel, fragen, [Erdkunde, Musik]);

            CollectionAssert.AreEqual(new[] { 100, 200, 300 },
                ergebnis.Belegungen.OrderBy(b => b.Zelle.Y).Select(b => b.Frage.Points).ToArray());
            Assert.IsTrue(ergebnis.Belegungen.All(b => b.Frage.CategoryId == Erdkunde.Id), "Eine fremde Kategorie kam in die Spalte.");
            Assert.AreEqual(0, ergebnis.Hinweise.Count);
        }

        [TestMethod]
        public void UsedQuestionsAndUncheckedDraftsAreNeverProposed()
        {
            var spiel = Feld(1, 3, "Musik");
            var liegt = Frage(Musik, 100);
            spiel.GameGridCoordinates[0].QuestionBaseId = liegt.Id;
            spiel.GameGridCoordinates[0].QuestionBase = liegt;

            var fragen = new[] { liegt, Frage(Musik, 200), Frage(Musik, 300, ungeprueft: true) };
            var ergebnis = SpielfeldFueller.Vorschlag(spiel, fragen, [Musik]);

            Assert.AreEqual(1, ergebnis.Belegungen.Count);
            Assert.AreEqual(200, ergebnis.Belegungen[0].Frage.Points);
            Assert.IsTrue(ergebnis.Hinweise.Single().Contains("1 von 2"), ergebnis.Hinweise.Single());
        }

        [TestMethod]
        public void WithoutAMatchingHeaderTheColumnFollowsWhatAlreadyLiesThere()
        {
            var spiel = Feld(2, 2, "", "Unbekannt");
            var liegt = Frage(Musik, 100);
            spiel.GameGridCoordinates[0].QuestionBaseId = liegt.Id;
            spiel.GameGridCoordinates[0].QuestionBase = liegt;

            var ergebnis = SpielfeldFueller.Vorschlag(spiel, [liegt, Frage(Musik, 400), Frage(Erdkunde, 100)], [Musik, Erdkunde]);

            Assert.AreEqual(1, ergebnis.Belegungen.Count, "Nur Spalte 1 hat eine Kategorie.");
            Assert.AreEqual(Musik.Id, ergebnis.Belegungen[0].Frage.CategoryId);
            Assert.IsTrue(ergebnis.Hinweise.Any(h => h.Contains("„Unbekannt“")), string.Join("; ", ergebnis.Hinweise));
        }

        [TestMethod]
        public void NoQuestionLandsTwiceEvenWhenTwoColumnsShareACategory()
        {
            var spiel = Feld(2, 2, "Erdkunde", "Erdkunde");
            var ergebnis = SpielfeldFueller.Vorschlag(spiel, [Frage(Erdkunde, 100), Frage(Erdkunde, 200), Frage(Erdkunde, 300)], [Erdkunde]);

            Assert.AreEqual(3, ergebnis.Belegungen.Count);
            Assert.AreEqual(3, ergebnis.Belegungen.Select(b => b.Frage.Id).Distinct().Count());
        }

        /// <summary>Gegenprobe zur Zählung: mit Spalte = Index bekäme jede Spalte die Kategorie ihrer linken Nachbarin.</summary>
        [TestMethod]
        public void EachColumnFollowsItsOwnHeader()
        {
            var spiel = Feld(2, 1, "Erdkunde", "Musik");

            var ergebnis = SpielfeldFueller.Vorschlag(spiel, [Frage(Erdkunde, 100), Frage(Musik, 100)], [Erdkunde, Musik]);

            CollectionAssert.AreEqual(new[] { Erdkunde.Id, Musik.Id },
                ergebnis.Belegungen.OrderBy(b => b.Zelle.X).Select(b => b.Frage.CategoryId).ToArray());
        }

        [TestMethod]
        public void ColumnsThatStillCarryTheirNumberCountAsUnnamed()
        {
            var ergebnis = SpielfeldFueller.Vorschlag(Feld(1, 1, "1"), [], [Erdkunde]);

            StringAssert.Contains(ergebnis.Hinweise.Single(), "Spalte 1");
        }

        [TestMethod]
        public void QuestionsNeverPlayedComeFirst()
        {
            var spiel = Feld(1, 2, "Musik");
            var fragen = new[] { Gespielt(Frage(Musik, 100), 1), Frage(Musik, 200), Gespielt(Frage(Musik, 300), 1), Frage(Musik, 400) };

            var ergebnis = SpielfeldFueller.Vorschlag(spiel, fragen, [Musik]);

            CollectionAssert.AreEqual(new[] { 200, 400 }, ergebnis.Belegungen.OrderBy(b => b.Zelle.Y).Select(b => b.Frage.Points).ToArray());
            Assert.AreEqual(0, ergebnis.Hinweise.Count, string.Join("; ", ergebnis.Hinweise));
        }

        [TestMethod]
        public void PlayedQuestionsOnlyFillWhatIsMissingAndAreNamed()
        {
            var spiel = Feld(1, 3, "Musik");
            var oft = Gespielt(Frage(Musik, 100), 5);
            var fragen = new[] { oft, Frage(Musik, 200), Gespielt(Frage(Musik, 300), 1), Frage(Musik, 400) };

            var ergebnis = SpielfeldFueller.Vorschlag(spiel, fragen, [Musik]);

            CollectionAssert.AreEqual(new[] { 200, 300, 400 }, ergebnis.Belegungen.OrderBy(b => b.Zelle.Y).Select(b => b.Frage.Points).ToArray());
            StringAssert.Contains(ergebnis.Hinweise.Single(), "1 davon schon einmal gespielt");
        }

        [TestMethod]
        public void QuestionsPlannedForAnotherGameComeAfterTheFreeOnes()
        {
            var spiel = Feld(1, 1, "Musik");
            var verplant = Frage(Musik, 100);
            var frei = Frage(Musik, 500);

            var ergebnis = SpielfeldFueller.Vorschlag(spiel, [verplant, frei], [Musik], new HashSet<Guid> { verplant.Id });

            Assert.AreEqual(frei.Id, ergebnis.Belegungen.Single().Frage.Id);
        }

        /// <summary>Eine einzelne Lücke ganz unten bekommt eine schwere Frage, nicht die leichteste.</summary>
        [TestMethod]
        public void ASingleGapAtTheBottomTakesAHardQuestion()
        {
            var spiel = Feld(1, 3, "Musik");

            foreach (var zelle in spiel.GameGridCoordinates.Where(z => z.Y < 2))
                zelle.QuestionBaseId = Guid.NewGuid();

            var ergebnis = SpielfeldFueller.Vorschlag(spiel, [Frage(Musik, 100), Frage(Musik, 200), Frage(Musik, 500)], [Musik]);

            Assert.AreEqual(500, ergebnis.Belegungen.Single().Frage.Points);
        }
    }
}
