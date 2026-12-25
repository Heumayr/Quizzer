using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;

namespace Quizzer.LogicUnitTests.DataModels.Questions
{
    [TestClass]
    public class SpaltenkategorieUnitTests
    {
        private static readonly Category Musik = new() { Id = Guid.NewGuid(), Designation = "Musik" };
        private static readonly Category Sport = new() { Id = Guid.NewGuid(), Designation = "Sport" };

        private static readonly QuestionBase Lauf = new DefaultQuestion { Id = Guid.NewGuid(), CategoryId = Sport.Id };

        private static Guid? Fuer(string? kopf, params GameGridCoordinate[] zellen)
        {
            var spiel = new Game { GameGridCoordinates = [.. zellen] };

            if (kopf != null)
                spiel.Headers.Add(new Header { HeaderType = HeaderType.Column, Index = 1, Designation = kopf });

            // Eine gleichnamige Zeile darf die Spalte nicht bestimmen.
            spiel.Headers.Add(new Header { HeaderType = HeaderType.Row, Index = 1, Designation = "Musik" });

            return Spaltenkategorie.Fuer(spiel, 1, [Lauf], [Musik, Sport]);
        }

        [TestMethod]
        public void TheHeadingDecidesBeforeTheContent()
            => Assert.AreEqual(Musik.Id, Fuer(" musik ", new GameGridCoordinate { X = 1, QuestionBaseId = Lauf.Id }));

        [TestMethod]
        public void WithoutAMatchingHeadingTheContentDecides()
        {
            // Nur die Kennung - so kommen die Zellen im Spielaufbau an.
            Assert.AreEqual(Sport.Id, Fuer("Buntes", new GameGridCoordinate { X = 1, QuestionBaseId = Lauf.Id }));
            Assert.IsNull(Fuer("Buntes", new GameGridCoordinate { X = 0, QuestionBaseId = Lauf.Id }), "Eine andere Spalte zählte mit.");
            Assert.IsNull(Fuer(null));
        }
    }
}
