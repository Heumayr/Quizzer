using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Helpers;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;

namespace Quizzer.LogicUnitTests.DataModels
{
    /// <summary>Der Vergleich, an dem die Rückfrage „ungespeicherte Änderungen" hängt.</summary>
    [TestClass]
    public class EntityFingerprintUnitTests
    {
        [TestMethod]
        public void EveryStoredValueCountsIncludingThoseOfTheSubclass()
        {
            var frage = new AppreciateQestion { Id = Guid.NewGuid(), Designation = "A" };
            var vorher = EntityFingerprint.Of(frage);

            frage.ExpectedValue = 12.5;
            var mitSollwert = EntityFingerprint.Of(frage);
            frage.Notes = "geprüft";

            Assert.AreNotEqual(vorher, mitSollwert, "Ein Feld der Unterklasse fehlt im Vergleich.");
            Assert.AreNotEqual(mitSollwert, EntityFingerprint.Of(frage), "Ein Feld der Basisklasse fehlt im Vergleich.");
        }

        [TestMethod]
        public void ReferencesRowVersionAndIgnoredFieldsDoNotCount()
        {
            var spiel = new Game { Id = Guid.NewGuid() };
            var vorher = EntityFingerprint.Of(spiel, nameof(Game.Phase));

            spiel.RowVersion = [1, 2, 3];
            spiel.Moderator = new Player();
            spiel.Headers.Add(new Header());
            spiel.Phase = 3;

            Assert.AreEqual(vorher, EntityFingerprint.Of(spiel, nameof(Game.Phase)));
            Assert.AreNotEqual(vorher, EntityFingerprint.Of(spiel), "Ohne Ausnahme muss die Phase zählen - sonst misst der Test nichts.");
        }

        [TestMethod]
        public void ATextCannotPretendToBeAnotherField()
        {
            var a = new Category { Designation = "x|Id=1:y" };
            var b = new Category { Designation = "x" };

            Assert.AreNotEqual(EntityFingerprint.Of(a), EntityFingerprint.Of(b));
        }
    }
}
