using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels;
using Quizzer.Logic.Demo;
using Quizzer.Views.Demospiele;
using System.IO;
using System.Windows;

namespace Quizzer.UnitTests.Views
{
    /// <summary>Die Demospiele beim Programmstart (M69): wer anlegen darf, was gemerkt wird und was im Startfenster steht.</summary>
    [TestClass]
    public class DemospielstartUnitTests
    {
        private readonly string ordner = Path.Combine(Path.GetTempPath(), $"quizzer-demostand-{Guid.NewGuid():N}");

        [TestInitialize]
        public void SetUp()
        {
            TestEnvironment.ClearDiscardedChanges();
            UserSettings.UseFolderForTests(ordner);
        }

        [TestCleanup]
        public async Task TearDown()
        {
            await DemoDataRemover.RemoveAsync();
            UserSettings.UseFolderForTests(null);
            TestEnvironment.ClearDiscardedChanges();

            if (Directory.Exists(ordner))
                Directory.Delete(ordner, recursive: true);
        }

        [TestMethod]
        [DataRow(false, false, null, true, false, DisplayName = "ohne Server")]
        [DataRow(true, true, false, true, false, DisplayName = "Admin, nie zurückgesetzt")]
        [DataRow(true, true, true, false, false, DisplayName = "Admin nach dem Zurücksetzen")]
        [DataRow(true, false, false, false, true, DisplayName = "gewöhnliches Konto")]
        public void OnlyTheAdminOfANeverResetServerCreates(bool amServer, bool admin, bool? zurueckgesetzt, bool darf, bool nurEigene)
        {
            var ich = Guid.NewGuid();
            var auftrag = Demospielstart.Auftrag(amServer, admin, zurueckgesetzt, ich);

            Assert.IsNotNull(auftrag);
            Assert.AreEqual(darf, auftrag.DarfAnlegen);
            Assert.AreEqual(nurEigene ? ich : null, auftrag.NurGeleitetVon);
        }

        /// <summary>Unbekannt ist nicht „nie zurückgesetzt" - ohne Verbindung geschieht nichts.</summary>
        [TestMethod]
        public void WithoutAConnectionNothingHappens()
        {
            Assert.IsNull(Demospielstart.Auftrag(amServer: true, admin: true, zurueckgesetzt: null, Guid.NewGuid()));
            Assert.IsNull(Demospielstart.Auftrag(amServer: false, admin: false, zurueckgesetzt: null, leiter: null));
        }

        [TestMethod]
        public async Task TheFirstStartSaysWhatItCreatedAndTheSecondStaysSilent()
        {
            var auftrag = new Demospielpflege.Auftrag(null, DarfAnlegen: true);
            var erster = new Demospielstart();
            await erster.PflegeAsync(auftrag);

            StringAssert.Contains(erster.Hinweis, $"„{DemoRundgang.Name}“ und „{DemoDataSeeder.TeamabendName}“");
            Assert.AreEqual(Visibility.Visible, erster.HinweisVisibility);
            Assert.IsTrue(UserSettings.Load().Demostand!.ContainsKey(Demospielstart.Datenbank), "Der Stand ist nicht gemerkt.");

            // Alles gelöscht: der gemerkte Stand hält, dass es nicht wiederkommt.
            await DemoDataRemover.RemoveAsync();

            var zweiter = new Demospielstart();
            await zweiter.PflegeAsync(auftrag);

            Assert.AreEqual(string.Empty, zweiter.Hinweis);
            Assert.AreEqual(Visibility.Collapsed, zweiter.HinweisVisibility);
        }
    }
}
