using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels;
using Quizzer.Server;
using System.IO;

namespace Quizzer.UnitTests.Server
{
    /// <summary>
    /// Ein weitergegebenes Paket bringt die Serveradresse mit (M38) - aber nur für den, der noch keine
    /// eingetragen hat. Eine Vorgabe, die eine eigene Einstellung überschreibt, hängte diesen PC still
    /// vom eigenen Server ab.
    /// </summary>
    [TestClass]
    public class ServerPresetUnitTests
    {
        private const string Tunnel = "https://quizzer.example.org";

        private string basis = string.Empty;

        private string ordnerVorher = string.Empty;

        [TestInitialize]
        public void SetUp()
        {
            basis = Path.Combine(Path.GetTempPath(), "quizzer-vorgabe-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(basis, "programm"));
            ordnerVorher = ServerPreset.Folder;
            ServerPreset.Folder = Path.Combine(basis, "programm");
            UserSettings.UseFolderForTests(Path.Combine(basis, "einstellungen"));
        }

        [TestCleanup]
        public void TearDown()
        {
            ServerPreset.Folder = ordnerVorher;
            UserSettings.UseFolderForTests(null);
            if (Directory.Exists(basis))
                Directory.Delete(basis, recursive: true);
        }

        private void Vorgabe(string inhalt)
            => File.WriteAllText(Path.Combine(basis, "programm", ServerPreset.FileName), inhalt);

        [TestMethod]
        public void OnTheFirstStartTheAddressFromThePackageSwitchesToServerMode()
        {
            Vorgabe($$"""{ "ServerUrl": "{{Tunnel}}" }""");

            Assert.IsTrue(ServerPreset.ApplyIfUnset());

            var werte = UserSettings.Load();
            Assert.IsTrue(werte.UseServer);
            Assert.AreEqual(Tunnel, werte.ServerUrl);
            Assert.IsNull(werte.ServerCertificateSha256, "Am Tunnel gilt das öffentliche Zertifikat - ein Fingerabdruck liesse die Anmeldung scheitern.");
        }

        [TestMethod]
        public void TheOtherSettingsOfTheUserSurvive()
        {
            UserSettings.Save(@"D:\Bilder", null);
            Vorgabe($$"""{ "ServerUrl": "{{Tunnel}}" }""");

            Assert.IsTrue(ServerPreset.ApplyIfUnset());

            Assert.AreEqual(@"D:\Bilder", UserSettings.Load().FilePathQuizzer);
            Assert.AreEqual(Tunnel, UserSettings.Load().ServerUrl);
        }

        [TestMethod]
        public void AnAddressAlreadyEnteredWins()
        {
            UserSettings.SaveServer(true, "https://127.0.0.1:8543", "AB12", "leitung");
            Vorgabe($$"""{ "ServerUrl": "{{Tunnel}}" }""");

            Assert.IsFalse(ServerPreset.ApplyIfUnset());

            var werte = UserSettings.Load();
            Assert.AreEqual("https://127.0.0.1:8543", werte.ServerUrl);
            Assert.AreEqual("AB12", werte.ServerCertificateSha256);
            Assert.AreEqual("leitung", werte.LastUserName);
        }

        [TestMethod]
        public void AServerSwitchedOffByTheUserStaysOff()
        {
            UserSettings.SaveServer(false, "https://127.0.0.1:8543", null, null);
            Vorgabe($$"""{ "ServerUrl": "{{Tunnel}}" }""");

            Assert.IsFalse(ServerPreset.ApplyIfUnset());

            Assert.IsFalse(UserSettings.Load().UseServer);
            Assert.AreEqual("https://127.0.0.1:8543", UserSettings.Load().ServerUrl);
        }

        [TestMethod]
        public void WithoutAPresetNoSettingsFileComesIntoBeing()
        {
            Assert.IsFalse(ServerPreset.ApplyIfUnset());

            Assert.IsFalse(UserSettings.Exists(), "Ohne Vorgabe muss der Start bleiben wie bisher - Einzelbetrieb, keine Datei.");
        }

        [TestMethod]
        [DataRow("kein json")]
        [DataRow("""{ "ServerUrl": "http://quizzer.example.org" }""")]
        [DataRow("""{ "ServerUrl": "" }""")]
        [DataRow("""{ }""")]
        public void AnUnusablePresetChangesNothingAndDoesNotThrow(string inhalt)
        {
            Vorgabe(inhalt);

            Assert.IsFalse(ServerPreset.ApplyIfUnset());

            Assert.IsFalse(UserSettings.Exists());
        }
    }
}
