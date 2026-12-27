using Microsoft.Data.SqlClient;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Context;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Logic.Sicherung;

namespace Quizzer.LogicUnitTests.Logic.Sicherung
{
    /// <summary>
    /// Sichern und Zurueckholen gegen einen echten SQL Server (M82), auf einer eigenen Wegwerfdatenbank.
    /// <para>
    /// Der Server schreibt die Datei selbst. Bei LocalDB genuegt der Temp-Ordner; laeuft er im Container, nennt
    /// <c>QUIZZER_SQL_AUSTAUSCH</c> einen Ordner, den beide sehen (<c>.harness/tools/cloud/einrichten.sh</c>).
    /// </para>
    /// </summary>
    [TestClass]
    public class DatenbanksicherungUnitTests
    {
        private const string AustauschVariable = "QUIZZER_SQL_AUSTAUSCH";

        private string ordner = string.Empty;

        [TestInitialize]
        public void SetUp()
        {
            var austausch = Environment.GetEnvironmentVariable(AustauschVariable);

            if (austausch == null && Environment.GetEnvironmentVariable(DatabaseInitializer.TestServerVariable) != null)
                Assert.Inconclusive($"Der SQL Server im Container braucht einen gemeinsamen Ordner, siehe {AustauschVariable}.");

            ordner = Path.Combine(austausch ?? Path.GetTempPath(), "quizzer-sicherung-" + Guid.NewGuid());
            UserSettings.UseFolderForTests(ordner);
            Directory.CreateDirectory(Sicherungsablage.Ordner);

            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(Sicherungsablage.Ordner, (UnixFileMode)0b111_111_111);

            Settings.ConnectionString = DatabaseInitializer.WithDatabase(TestDatabase.ConnectionString, "Quizzer_Sicherung_Tests");
            DatabaseInitializer.GuardIsTestDatabase(Settings.ConnectionString);

            // Bricht ein Test mitten im Zurueckholen ab, steht die Datenbank auf halbem Weg - EF kann sie dann nicht mehr loeschen.
            AmServer("DROP DATABASE IF EXISTS Quizzer_Sicherung_Tests");
            DatabaseInitializer.RecreateForTests();
        }

        [TestCleanup]
        public void TearDown()
        {
            if (ordner.Length == 0)
                return;

            SqlConnection.ClearAllPools();
            DatabaseInitializer.DropForTests();
            Settings.ConnectionString = TestDatabase.ConnectionString;
            UserSettings.UseFolderForTests(null);
            Directory.Delete(ordner, recursive: true);
        }

        private static void AmServer(string sql, string pfad = "")
        {
            using var verbindung = new SqlConnection(DatabaseInitializer.WithDatabase(TestDatabase.ConnectionString, "master"));
            verbindung.Open();
            using var befehl = new SqlCommand(sql, verbindung);
            befehl.Parameters.AddWithValue("@pfad", pfad);
            befehl.ExecuteNonQuery();
        }

        private static async Task SpielerAnlegenAsync(string name)
        {
            using var spieler = new PlayersController();
            await spieler.UpsertAsync(new Player { Id = Guid.NewGuid(), Designation = name });
            await spieler.SaveChangesAsync();
        }

        private static async Task<string> NamenAsync()
        {
            using var spieler = new PlayersController();
            return string.Join(",", (await spieler.GetAllAsync()).Select(p => p.Designation).Order());
        }

        [TestMethod]
        public async Task ABackupBringsBackExactlyItsState()
        {
            await SpielerAnlegenAsync("Vorher");
            var sicherung = Datenbanksicherung.Anlegen(Sicherungsanlass.VonHand);
            await SpielerAnlegenAsync("Nachher");
            Assert.AreEqual("Nachher,Vorher", await NamenAsync());

            Datenbanksicherung.Zurueckholen(sicherung);

            Assert.AreEqual("Vorher", await NamenAsync());
            Assert.IsGreaterThan(0, sicherung.Bytes);
            Assert.HasCount(1, Directory.GetFiles(Sicherungsablage.Ordner), "Ein Entwurf blieb liegen.");
        }

        /// <summary>Ein neuer Rechner: die Datenbank ist weg, der Ordner mit den Sicherungen noch da.</summary>
        [TestMethod]
        public async Task ABackupBringsBackADatabaseThatIsGone()
        {
            await SpielerAnlegenAsync("Vorher");
            var sicherung = Datenbanksicherung.Anlegen(Sicherungsanlass.VonHand);
            SqlConnection.ClearAllPools();
            DatabaseInitializer.DropForTests();
            Assert.IsFalse(DatabaseInitializer.Exists());

            Datenbanksicherung.Zurueckholen(sicherung);

            Assert.AreEqual("Vorher", await NamenAsync());
        }

        /// <summary>
        /// Ein Fehler mitten in der Datei faellt dem Server erst auf, wenn er den alten Stand schon ueberschrieben hat. Deshalb wird
        /// sie vorher ganz gelesen.
        /// </summary>
        [TestMethod]
        public async Task ADamagedBackupLeavesTheDatabaseAsItWas()
        {
            await SpielerAnlegenAsync("Vorher");
            var sicherung = Datenbanksicherung.Anlegen(Sicherungsanlass.VonHand);
            await SpielerAnlegenAsync("Nachher");

            // An Ort und Stelle: eine neu geschriebene Datei gehoerte im Container dem falschen Benutzer, und geprueft waere der Zugriff.
            using (var datei = File.OpenWrite(sicherung.Pfad))
            {
                datei.Position = datei.Length / 2;
                datei.Write(Enumerable.Repeat((byte)0xAA, 64 * 1024).ToArray());
            }

            var fehler = Assert.ThrowsExactly<SqlException>(() => Datenbanksicherung.Zurueckholen(sicherung));

            Assert.AreEqual(3189, fehler.Number, "Aufgefallen ist etwas anderes als der Schaden: " + fehler.Message);
            Assert.AreEqual("Nachher,Vorher", await NamenAsync());
        }

        /// <summary>Strom weg beim Zurueckholen: die Datenbank steht auf halbem Weg, und der naechste Versuch muss trotzdem gehen.</summary>
        [TestMethod]
        public async Task AHalfRestoredDatabaseCanBeRestoredAgain()
        {
            await SpielerAnlegenAsync("Vorher");
            var sicherung = Datenbanksicherung.Anlegen(Sicherungsanlass.VonHand);
            SqlConnection.ClearAllPools();

            AmServer("RESTORE DATABASE Quizzer_Sicherung_Tests FROM DISK = @pfad WITH REPLACE, NORECOVERY", sicherung.Pfad);

            Datenbanksicherung.Zurueckholen(sicherung);

            Assert.AreEqual("Vorher", await NamenAsync());
        }

        [TestMethod]
        public void TheDailyBackupHappensOnlyOnce()
        {
            Datenbanksicherung.TaeglichWennNoetig();
            Datenbanksicherung.TaeglichWennNoetig();

            Assert.AreEqual(Sicherungsanlass.Taeglich, Datenbanksicherung.Vorhandene().Single().Anlass);
        }

        /// <summary>Der Start wartet nicht auf eine Sicherung, die nicht geht - aber es steht im Protokoll.</summary>
        [TestMethod]
        public void AFailedDailyBackupIsWrittenDownInsteadOfThrown()
        {
            Settings.ConnectionString = DatabaseInitializer.WithDatabase(TestDatabase.ConnectionString, "Quizzer_Gibt_Es_Nicht_Tests");

            try
            {
                Datenbanksicherung.TaeglichWennNoetig();
            }
            finally
            {
                Settings.ConnectionString = DatabaseInitializer.WithDatabase(TestDatabase.ConnectionString, "Quizzer_Sicherung_Tests");
            }

            StringAssert.Contains(File.ReadAllText(Directory.GetFiles(Fehlerprotokoll.Ordner).Single()), "[Sicherung]");
        }
    }
}
