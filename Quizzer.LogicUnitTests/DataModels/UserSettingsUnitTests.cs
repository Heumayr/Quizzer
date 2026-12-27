using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels;

namespace Quizzer.LogicUnitTests.DataModels
{
    /// <summary>
    /// Die Einstellungen, die der Nutzer selbst setzt - Ablage, Überschreibung und Rückfall.
    /// <para>
    /// <b>Nutzerentscheidung vom 2026-09-06:</b> „wo das programm die ressourcen ablegt muss auch
    /// im programm konfigurierbar sein ... eigentlich alle einstellungen", weil er das Programm
    /// weitergeben will. Die <c>appsettings.json</c> liegt im Programmordner, in den ein
    /// Endnutzer nicht schreiben darf.
    /// </para>
    /// <para>
    /// <b>Die Ablage wird für diesen Testlauf umgelenkt.</b> Ohne das schriebe jede dieser
    /// Zusicherungen in die echten Einstellungen dessen, der den Testlauf startet - und die
    /// letzte hätte sie gelöscht.
    /// </para>
    /// </summary>
    [TestClass]
    public class UserSettingsUnitTests
    {
        private string ordner = string.Empty;
        private string datenordnerVorher = string.Empty;
        private string verbindungVorher = string.Empty;

        [TestInitialize]
        public void SetUp()
        {
            ordner = Path.Combine(Path.GetTempPath(), "quizzer-einstellungen-" + Guid.NewGuid());

            UserSettings.UseFolderForTests(ordner);

            datenordnerVorher = Settings.FilePathQuizzer;
            verbindungVorher = Settings.ConnectionString;
        }

        [TestCleanup]
        public void TearDown()
        {
            UserSettings.UseFolderForTests(null);

            Settings.FilePathQuizzer = datenordnerVorher;
            Settings.ConnectionString = verbindungVorher;

            if (Directory.Exists(ordner))
                Directory.Delete(ordner, recursive: true);
        }

        /// <summary>M32: die Vorbelegung neuer Fragen übersteht den Neustart und lässt den Rest stehen.</summary>
        [TestMethod]
        public void ThePresetOfNewQuestionsSurvivesARestart()
        {
            UserSettings.SaveScoresLeft(true);
            var kategorie = Guid.NewGuid();

            UserSettings.SaveVorbelegung(new(Quizzer.DataModels.Enumerations.QuestionType.Appreciate, kategorie, 300, 50, Quizzer.DataModels.Enumerations.Difficulty.Level4));

            var gelesen = UserSettings.Load();
            Assert.AreEqual(new UserSettings.VorbelegungWerte(Quizzer.DataModels.Enumerations.QuestionType.Appreciate, kategorie, 300, 50, Quizzer.DataModels.Enumerations.Difficulty.Level4), gelesen.Vorbelegung);
            Assert.IsTrue(gelesen.ScoresLeft, "Die Vorbelegung hat eine andere Einstellung überschrieben.");

            UserSettings.SaveToene(false);
            Assert.AreEqual(300, UserSettings.Load().Vorbelegung!.Punkte, "Eine andere Einstellung hat die Vorbelegung gelöscht.");
        }

        /// <summary>
        /// Eine beschädigte Datei wird vor dem Überschreiben beiseitegelegt (M82) - sonst löschte schon ein Klick auf „Töne"
        /// Datenbankverbindung und Serveradresse, ohne dass davon etwas übrig bliebe.
        /// </summary>
        [TestMethod]
        public void ADamagedFileIsKeptBeforeItIsReplaced()
        {
            Directory.CreateDirectory(ordner);
            const string beschaedigt = "{ \"MsSqlConString\": \"Server=mein-server;Data";
            File.WriteAllText(UserSettings.FilePath, beschaedigt);

            UserSettings.SaveToene(false);

            Assert.IsFalse(UserSettings.Load().Toene, "Die Änderung ist nicht angekommen.");
            Assert.AreEqual(beschaedigt, File.ReadAllText(UserSettings.DefektPfad));
        }

        /// <summary>
        /// Hält ein anderes Programm die Datei fest, wird gewartet und dann geworfen - nie auf leeren Werten weitergeschrieben (M82).
        /// </summary>
        [TestMethod]
        public void ALockedFileIsNeverReplacedByEmptyValues()
        {
            UserSettings.Save(@"C:\Eigener\Ordner", "Eigene-Verbindung");
            var vorher = File.ReadAllText(UserSettings.FilePath);

            using (new FileStream(UserSettings.FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.Throws<IOException>(() => UserSettings.SaveToene(false));

            Assert.AreEqual(vorher, File.ReadAllText(UserSettings.FilePath));

            UserSettings.SaveToene(false);
            Assert.AreEqual("Eigene-Verbindung", UserSettings.Load().MsSqlConString);
        }

        /// <summary>Gespeichert, gelesen, angewandt - und die Datei liegt beim Nutzer.</summary>
        [TestMethod]
        public void SavedValuesOverrideTheShippedDefaults()
        {
            Settings.FilePathQuizzer = @"C:\Vorgabe";
            Settings.ConnectionString = "Vorgabe-Verbindung";

            Assert.IsFalse(UserSettings.Exists(), "Vor dem Speichern darf keine Datei da sein.");

            UserSettings.Save(@"C:\Eigener\Ordner", "Eigene-Verbindung");

            Assert.IsTrue(UserSettings.Exists(), "Es wurde keine Datei geschrieben.");
            Assert.IsTrue(UserSettings.FilePath.StartsWith(ordner, StringComparison.Ordinal),
                "Die Datei liegt nicht im umgelenkten Ordner: " + UserSettings.FilePath);

            Assert.AreEqual(@"C:\Eigener\Ordner", Settings.FilePathQuizzer,
                "Der eigene Datenordner wurde nicht angewandt.");
            Assert.AreEqual("Eigene-Verbindung", Settings.ConnectionString,
                "Die eigene Verbindung wurde nicht angewandt.");

            // Und nach einem Neustart: Vorgaben laden, dann die eigenen darueber.
            Settings.FilePathQuizzer = @"C:\Vorgabe";
            Settings.ConnectionString = "Vorgabe-Verbindung";

            UserSettings.Apply();

            Assert.AreEqual(@"C:\Eigener\Ordner", Settings.FilePathQuizzer);
            Assert.AreEqual("Eigene-Verbindung", Settings.ConnectionString);
        }

        /// <summary>
        /// Ein leeres Feld lässt die Vorgabe stehen - es setzt sie nicht auf leer.
        /// <para>
        /// Die Gegenrichtung zur Zusicherung oben: ohne sie wäre ungeprüft, ob „nichts
        /// eingetragen" von „ausdrücklich leer" unterschieden wird. Eine leer gesetzte
        /// Verbindungszeichenfolge macht das Programm unstartbar.
        /// </para>
        /// </summary>
        [TestMethod]
        public void AnEmptyFieldLeavesTheDefaultAlone()
        {
            Settings.FilePathQuizzer = @"C:\Vorgabe";
            Settings.ConnectionString = "Vorgabe-Verbindung";

            UserSettings.Save(@"C:\Nur\Der\Ordner", string.Empty);

            Assert.AreEqual(@"C:\Nur\Der\Ordner", Settings.FilePathQuizzer);

            Assert.AreEqual("Vorgabe-Verbindung", Settings.ConnectionString,
                "Die leere Verbindung hat die Vorgabe ueberschrieben. Damit waere das Programm "
                + "nach dem Speichern nicht mehr startklar.");
        }

        /// <summary>
        /// Eine unlesbare Datei wirft nicht - sonst käme niemand mehr an die Maske heran, mit
        /// der er den Fehler beheben würde.
        /// </summary>
        [TestMethod]
        public void ABrokenFileIsIgnoredInsteadOfThrowing()
        {
            Directory.CreateDirectory(ordner);
            File.WriteAllText(UserSettings.FilePath, "{ das ist kein JSON");

            Settings.FilePathQuizzer = @"C:\Vorgabe";

            UserSettings.Apply();

            Assert.AreEqual(@"C:\Vorgabe", Settings.FilePathQuizzer,
                "Eine kaputte Datei hat die Vorgabe veraendert.");
        }

        /// <summary>
        /// <b>Die wichtigste Zusicherung dieser Klasse:</b> <c>LoadSettings</c> wendet die
        /// eigenen Werte <b>nicht</b> von selbst an.
        /// <para>
        /// Täte es das, griffe die Überschreibung auch dort, wo <c>DataContext</c> die
        /// Einstellungen lädt - und ein Testlauf schriebe in die <b>echte</b> Spieldatenbank
        /// dessen, der ihn gestartet hat. Genau dieselbe Verwechslung hat am 2026-09-06 schon
        /// einmal eine Messung verfälscht.
        /// </para>
        /// </summary>
        [TestMethod]
        public void LoadSettingsDoesNotApplyTheUsersValuesByItself()
        {
            UserSettings.Save(@"C:\Eigener\Ordner", "Eigene-Verbindung");

            Settings.LoadSettings();

            Assert.AreNotEqual("Eigene-Verbindung", Settings.ConnectionString,
                "LoadSettings hat die eigenen Werte angewandt. Dann greift die Ueberschreibung "
                + "auch im Testlauf und in jedem Werkzeug - und trifft die echte Spieldatenbank.");

            Assert.AreNotEqual(@"C:\Eigener\Ordner", Settings.FilePathQuizzer,
                "LoadSettings hat den eigenen Datenordner angewandt.");
        }

        /// <summary>
        /// Eine Datei von vor dem 2026-10-21 kennt den Schalter nicht - dann gilt "an", nicht der
        /// Vorgabewert von bool.
        /// </summary>
        [TestMethod]
        public void AnOlderFileKeepsAnimationsOn()
        {
            Directory.CreateDirectory(UserSettings.Folder);
            File.WriteAllText(UserSettings.FilePath, "{\"FilePathQuizzer\":null,\"MsSqlConString\":null}");

            Assert.IsTrue(UserSettings.Load().Animationen);

            UserSettings.SaveAnimationen(false);

            Assert.IsFalse(UserSettings.Load().Animationen, "Das Abschalten wurde nicht gemerkt.");
        }

        /// <summary>M67: eine ältere Datei kennt den Zoom nicht - dann gilt Originalgröße. Das Merken lässt den Rest stehen.</summary>
        [TestMethod]
        public void TheZoomIsOriginalSizeInAnOlderFileAndIsRememberedAlone()
        {
            Directory.CreateDirectory(UserSettings.Folder);
            File.WriteAllText(UserSettings.FilePath, "{\"FilePathQuizzer\":\"D:\\\\Quiz\",\"MsSqlConString\":null}");

            Assert.AreEqual(1, UserSettings.Load().Zoom);

            UserSettings.SaveZoom(1.5);
            UserSettings.SaveToene(false);

            Assert.AreEqual(1.5, UserSettings.Load().Zoom);
            Assert.AreEqual(@"D:\Quiz", UserSettings.Load().FilePathQuizzer);
        }

        /// <summary>M82: eine ältere Datei kennt die Lautstärke nicht - dann ist es so laut wie vor dem Regler.</summary>
        [TestMethod]
        public void TheVolumeStaysAsItWasInAnOlderFileAndIsRememberedAlone()
        {
            Directory.CreateDirectory(UserSettings.Folder);
            File.WriteAllText(UserSettings.FilePath, "{\"FilePathQuizzer\":\"D:\\\\Quiz\",\"MsSqlConString\":null}");

            Assert.AreEqual(50, UserSettings.Load().Lautstaerke);

            UserSettings.SaveLautstaerke(20);
            UserSettings.SaveToene(false);

            Assert.AreEqual(20, UserSettings.Load().Lautstaerke);
            Assert.AreEqual(@"D:\Quiz", UserSettings.Load().FilePathQuizzer);
        }

        /// <summary>V5: Töne sind in einer älteren Datei an, und das Abschalten lässt den Rest stehen.</summary>
        [TestMethod]
        public void TonesAreOnInAnOlderFileAndSwitchOffAlone()
        {
            Directory.CreateDirectory(UserSettings.Folder);
            File.WriteAllText(UserSettings.FilePath, "{\"FilePathQuizzer\":\"D:\\\\Quiz\",\"MsSqlConString\":null,\"Animationen\":false}");

            Assert.IsTrue(UserSettings.Load().Toene);

            UserSettings.SaveToene(false);

            var werte = UserSettings.Load();
            Assert.IsFalse(werte.Toene, "Das Abschalten wurde nicht gemerkt.");
            Assert.IsFalse(werte.Animationen, "Das Merken der Töne hat die Animationen umgestellt.");
            Assert.AreEqual(@"D:\Quiz", werte.FilePathQuizzer);
        }

        /// <summary>
        /// Die Platzierung des Punktestands (2026-10-21) wird gemerkt - und das Merken laesst
        /// Ordner, Datenbank und Serverangaben stehen.
        /// </summary>
        [TestMethod]
        public void ThePlacementOfTheScoresIsRememberedAlone()
        {
            UserSettings.Save(@"C:\Eigener\Ordner", "Eigene-Verbindung");
            UserSettings.SaveServer(true, "https://quiz.example:8443", null, "anna");

            UserSettings.SaveScoresLeft(true);

            var werte = UserSettings.Load();

            Assert.IsTrue(werte.ScoresLeft);
            Assert.AreEqual("Eigene-Verbindung", werte.MsSqlConString);
            Assert.AreEqual("https://quiz.example:8443", werte.ServerUrl);
            Assert.IsTrue(werte.UseServer);

            UserSettings.Save(@"C:\Anderer\Ordner", "Eigene-Verbindung");

            Assert.IsTrue(UserSettings.Load().ScoresLeft, "Speichern des Ordners hat die Platzierung vergessen.");
        }

        private static void Schreibe(UserSettings.Werte werte)
        {
            Directory.CreateDirectory(UserSettings.Folder);
            File.WriteAllText(UserSettings.FilePath, System.Text.Json.JsonSerializer.Serialize(werte));
        }

        private static readonly UserSettings.Werte ZweiServer = new(null, null, UseServer: true,
            ServerUrl: "https://quizzer.example.org", LastUserName: "anna", ScoresLeft: true, ServerName: "Echt",
            OtherServerName: "Prüfstand", OtherServerUrl: "https://localhost:8544", OtherServerCertificateSha256: "AB12",
            OtherLastUserName: "leitung-1");

        /// <summary>
        /// <b>M42:</b> der Wechsel tauscht den ganzen Platz - Adresse, Fingerabdruck, Name, letzter
        /// Benutzername - und zweimal gewechselt ist alles wie vorher. Fehlte der Fingerabdruck,
        /// scheiterte der Prüfstand am selbst erzeugten Zertifikat; fehlte der Name, stünde der
        /// falsche Benutzer im Anmeldefenster.
        /// </summary>
        [TestMethod]
        public void SwitchingServersSwapsTheWholeSlotAndBack()
        {
            Schreibe(ZweiServer);

            Assert.IsTrue(UserSettings.SwitchServer());

            var w = UserSettings.Load();
            Assert.AreEqual(("https://localhost:8544", "AB12", "leitung-1", "Prüfstand"),
                (w.ServerUrl, w.ServerCertificateSha256, w.LastUserName, w.ServerName));
            Assert.AreEqual(("https://quizzer.example.org", (string?)null, "anna", "Echt"),
                (w.OtherServerUrl, w.OtherServerCertificateSha256, w.OtherLastUserName, w.OtherServerName));
            Assert.IsTrue(w.ScoresLeft, "Was nicht zum Server gehört, bleibt.");

            Assert.IsTrue(UserSettings.SwitchServer());
            Assert.AreEqual(ZweiServer, UserSettings.Load());
        }

        [TestMethod]
        public void WithoutASecondServerNothingIsSwitched()
        {
            Schreibe(ZweiServer with { OtherServerUrl = null });

            Assert.IsFalse(UserSettings.SwitchServer());

            Assert.AreEqual("https://quizzer.example.org", UserSettings.Load().ServerUrl);
        }
    }
}
