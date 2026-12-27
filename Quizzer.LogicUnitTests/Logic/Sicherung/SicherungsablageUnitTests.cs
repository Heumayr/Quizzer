using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels;
using Quizzer.Logic.Sicherung;

namespace Quizzer.LogicUnitTests.Logic.Sicherung
{
    /// <summary>Was im Sicherungsordner liegt, was davon in der Auswahl steht und was weggeraeumt wird (M82) - ohne Datenbank.</summary>
    [TestClass]
    public class SicherungsablageUnitTests
    {
        private const string Datenbank = "Quizzer";
        private static readonly DateTime Abend = new(2026, 12, 27, 20, 15, 30);

        private string ordner = string.Empty;

        [TestInitialize]
        public void SetUp()
        {
            ordner = Path.Combine(Path.GetTempPath(), "quizzer-ablage-" + Guid.NewGuid());
            UserSettings.UseFolderForTests(ordner);
            Directory.CreateDirectory(Sicherungsablage.Ordner);
        }

        [TestCleanup]
        public void TearDown()
        {
            UserSettings.UseFolderForTests(null);
            Directory.Delete(ordner, recursive: true);
        }

        private static void Lege(Sicherungsanlass anlass, DateTime zeitpunkt, string datenbank = Datenbank)
            => File.WriteAllText(Sicherungsablage.PfadFuer(datenbank, anlass, zeitpunkt), "x");

        [TestMethod]
        public void TheFileNameCarriesDateAndReason()
        {
            Lege(Sicherungsanlass.VorAktualisierung, Abend);

            var datei = Sicherungsablage.Vorhandene(Datenbank).Single();

            Assert.AreEqual("Quizzer-2026-12-27-201530-VorAktualisierung.bak", Path.GetFileName(datei.Pfad));
            Assert.AreEqual(Abend, datei.Zeitpunkt);
            Assert.AreEqual(Sicherungsanlass.VorAktualisierung, datei.Anlass);
        }

        /// <summary>
        /// Eine Sicherung aus einer anderen Datenbank zurueckzuholen ersetzte den falschen Bestand. Angefangene (<c>.teil</c>)
        /// und umbenannte Dateien sind keine, die das Programm versprechen kann.
        /// </summary>
        [TestMethod]
        public void OnlyFinishedBackupsOfThisDatabaseAreOffered()
        {
            Lege(Sicherungsanlass.VonHand, Abend);
            Lege(Sicherungsanlass.VonHand, Abend, "Quizzer-Zwei");
            File.WriteAllText(Sicherungsablage.PfadFuer(Datenbank, Sicherungsanlass.VonHand, Abend.AddDays(1)) + ".teil", "x");
            File.WriteAllText(Path.Combine(Sicherungsablage.Ordner, "Quizzer-alt.bak"), "x");
            File.WriteAllText(Path.Combine(Sicherungsablage.Ordner, "Quizzer-2026-12-27-201530-Irgendwas.bak"), "x");

            Assert.AreEqual(Abend, Sicherungsablage.Vorhandene(Datenbank).Single().Zeitpunkt);
            Assert.HasCount(1, Sicherungsablage.Vorhandene("Quizzer-Zwei"));
        }

        [TestMethod]
        public void OnceADayIsEnough()
        {
            Assert.IsTrue(Sicherungsablage.TaeglicheFaellig(Datenbank, Abend), "Ohne eine einzige Sicherung ist sie fällig.");

            Lege(Sicherungsanlass.VonHand, Abend);

            Assert.IsFalse(Sicherungsablage.TaeglicheFaellig(Datenbank, Abend.AddHours(2)));
            Assert.IsTrue(Sicherungsablage.TaeglicheFaellig(Datenbank, Abend.AddHours(4)), "Nach Mitternacht beginnt ein neuer Tag.");
        }

        /// <summary>Viele tägliche duerfen die eine vor der Aktualisierung nicht verdraengen, und von Hand angelegte bleiben immer.</summary>
        [TestMethod]
        public void EveryReasonHasItsOwnLimit()
        {
            Lege(Sicherungsanlass.VorAktualisierung, Abend.AddYears(-1));

            for (var tag = 0; tag < 14; tag++)
            {
                Lege(Sicherungsanlass.Taeglich, Abend.AddDays(tag));
                Lege(Sicherungsanlass.VonHand, Abend.AddDays(tag).AddMinutes(1));
            }

            Sicherungsablage.Aufraeumen(Datenbank);
            var rest = Sicherungsablage.Vorhandene(Datenbank);

            Assert.AreEqual(1, rest.Count(d => d.Anlass == Sicherungsanlass.VorAktualisierung));
            Assert.AreEqual(14, rest.Count(d => d.Anlass == Sicherungsanlass.VonHand));

            var taeglich = rest.Where(d => d.Anlass == Sicherungsanlass.Taeglich).Select(d => d.Zeitpunkt).ToList();
            Assert.HasCount(10, taeglich);
            Assert.AreEqual(Abend.AddDays(4), taeglich.Min(), "Weggeräumt werden die ältesten.");
        }
    }
}
