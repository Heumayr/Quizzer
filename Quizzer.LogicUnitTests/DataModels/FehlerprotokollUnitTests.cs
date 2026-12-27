using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels;

namespace Quizzer.LogicUnitTests.DataModels
{
    /// <summary>Was schiefging, steht danach in einer Datei (M82) - und das Schreiben selbst stört nie.</summary>
    [TestClass]
    public class FehlerprotokollUnitTests
    {
        private string ordner = string.Empty;

        [TestInitialize]
        public void SetUp()
        {
            ordner = Path.Combine(Path.GetTempPath(), "quizzer-protokoll-" + Guid.NewGuid());
            UserSettings.UseFolderForTests(ordner);
        }

        [TestCleanup]
        public void TearDown()
        {
            UserSettings.UseFolderForTests(null);

            if (Directory.Exists(ordner))
                Directory.Delete(ordner, recursive: true);
            else if (File.Exists(ordner))
                File.Delete(ordner);
        }

        [TestMethod]
        public void AnErrorIsWrittenWithItsAreaAndItsStack()
        {
            var tag = new DateTime(2026, 12, 27, 21, 15, 3);

            try
            {
                throw new InvalidOperationException("Beamer weg");
            }
            catch (InvalidOperationException ex)
            {
                Fehlerprotokoll.Schreibe("Oberfläche", ex.ToString(), tag);
            }

            var text = File.ReadAllText(Path.Combine(ordner, "Protokoll", "quizzer-2026-12-27.log"));

            StringAssert.StartsWith(text, "2026-12-27 21:15:03.000 [Oberfläche] ");
            StringAssert.Contains(text, "Beamer weg");
            StringAssert.Contains(text, nameof(AnErrorIsWrittenWithItsAreaAndItsStack), "Ohne Stapel ist der Eintrag nichts wert.");
        }

        /// <summary>Weggeräumt wird nach Tagen mit Einträgen - die ältesten zuerst, fremde Dateien nie.</summary>
        [TestMethod]
        public void OnlyTheLatestDaysStay()
        {
            var erster = new DateTime(2026, 1, 1);
            Directory.CreateDirectory(Fehlerprotokoll.Ordner);
            var fremd = Path.Combine(Fehlerprotokoll.Ordner, "notiz.txt");
            File.WriteAllText(fremd, "bleibt");

            for (var i = 0; i < Fehlerprotokoll.Aufbewahrt + 3; i++)
                Fehlerprotokoll.Schreibe("Programm", "Start", erster.AddDays(i));

            Assert.HasCount(Fehlerprotokoll.Aufbewahrt, Directory.GetFiles(Fehlerprotokoll.Ordner, "*.log"));
            Assert.IsFalse(File.Exists(Fehlerprotokoll.DateiFuer(erster)), "Der älteste Tag liegt noch da.");
            Assert.IsTrue(File.Exists(Fehlerprotokoll.DateiFuer(erster.AddDays(Fehlerprotokoll.Aufbewahrt + 2))), "Der neueste Tag fehlt.");
            Assert.IsTrue(File.Exists(fremd));
        }

        /// <summary>Ein Fehler, der in einer Schleife kommt, füllt nicht die Platte.</summary>
        [TestMethod]
        public void ADayDoesNotGrowWithoutLimit()
        {
            var tag = new DateTime(2026, 12, 27);
            var happen = new string('x', 300_000);

            for (var i = 0; i < 20; i++)
                Fehlerprotokoll.Schreibe("Oberfläche", happen, tag);

            Assert.IsLessThan(Fehlerprotokoll.HoechsteGroesse + happen.Length + 200, new FileInfo(Fehlerprotokoll.DateiFuer(tag)).Length);
        }

        /// <summary>Der Ordner lässt sich nicht anlegen, weil dort eine Datei liegt - gemeldet wird trotzdem ohne zweiten Fehler.</summary>
        [TestMethod]
        public void AnUnwritableFolderDoesNotThrow()
        {
            File.WriteAllText(ordner, "im Weg");

            Fehlerprotokoll.Schreibe("Oberfläche", new InvalidOperationException("egal"));

            Assert.AreEqual("im Weg", File.ReadAllText(ordner));
        }
    }
}
