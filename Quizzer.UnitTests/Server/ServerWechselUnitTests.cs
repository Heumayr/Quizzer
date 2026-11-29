using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.Server;
using Quizzer.Views;
using System.IO;
using System.Text.Json;
using System.Windows;

namespace Quizzer.UnitTests.Server
{
    /// <summary>
    /// Zwischen Echt und Prüfstand wechseln (M42): der Knopf nur mit zweitem Server, im
    /// Anmeldefenster ein Tausch samt Neuladen, im Hauptfenster ein Neustart <b>ohne</b> Abmelden.
    /// </summary>
    [TestClass]
    public class ServerWechselUnitTests
    {
        private string ordner = string.Empty;

        private int neustarts;

        [TestInitialize]
        public void SetUp()
        {
            ordner = Path.Combine(Path.GetTempPath(), "quizzer-wechsel-" + Guid.NewGuid().ToString("N"));
            UserSettings.UseFolderForTests(ordner);
            neustarts = 0;
            AppRestart.Current = () => neustarts++;
        }

        [TestCleanup]
        public void TearDown()
        {
            AppRestart.Reset();
            UserPrompt.Reset();
            UserSettings.UseFolderForTests(null);
            if (Directory.Exists(ordner))
                Directory.Delete(ordner, recursive: true);
        }

        private static void Schreibe(bool mitZweitem)
        {
            Directory.CreateDirectory(UserSettings.Folder);
            var werte = new UserSettings.Werte(null, null, UseServer: true, ServerUrl: "https://quizzer.example.org",
                ServerName: "Echt", LastUserName: "anna", RememberSignIn: true,
                OtherServerName: mitZweitem ? "Prüfstand" : null, OtherServerUrl: mitZweitem ? "https://localhost:8544" : null,
                OtherServerCertificateSha256: "AB12", OtherLastUserName: "leitung-1");
            File.WriteAllText(UserSettings.FilePath, JsonSerializer.Serialize(werte));
        }

        [TestMethod]
        public void TheSwitchIsOfferedOnlyWithASecondServer()
        {
            Schreibe(mitZweitem: false);
            Assert.AreEqual(Visibility.Collapsed, new ServerLoginViewModel().SwitchServerVisibility);
            Assert.AreEqual(Visibility.Collapsed, new MainViewModel().SwitchServerVisibility);

            Schreibe(mitZweitem: true);
            var vm = new ServerLoginViewModel();
            Assert.AreEqual(Visibility.Visible, vm.SwitchServerVisibility);
            Assert.AreEqual("Zu „Prüfstand“ wechseln", vm.SwitchServerText);
            Assert.AreEqual("(Echt)", vm.ServerNameText);
        }

        [TestMethod]
        public async Task TheLoginWindowSwapsAndReloads()
        {
            Schreibe(mitZweitem: true);
            var neuGeladen = 0;
            var vm = new ServerLoginViewModel { Password = "geheim", ReloadForTests = () => { neuGeladen++; return Task.CompletedTask; } };

            await ((AsyncRelayCommand)vm.SwitchServerCommand).ExecuteAsync(null);

            Assert.AreEqual("https://localhost:8544", UserSettings.Load().ServerUrl);
            Assert.AreEqual(1, neuGeladen, "Nach dem Tausch muss das Fenster den anderen Server fragen.");
            Assert.AreEqual(string.Empty, vm.Password, "Ein Kennwort gehört zum alten Server.");
            Assert.AreEqual("(Prüfstand)", vm.ServerNameText);
        }

        [TestMethod]
        public async Task TheMainWindowRestartsWithoutSigningOut()
        {
            Schreibe(mitZweitem: true);
            UserPrompt.Current = new RecordingUserPrompt(answer: true);

            await ((AsyncRelayCommand)new MainViewModel().SwitchServerCommand).ExecuteAsync(null);

            Assert.AreEqual("https://localhost:8544", UserSettings.Load().ServerUrl);
            Assert.AreEqual(1, neustarts);
            Assert.IsTrue(UserSettings.Load().RememberSignIn, "Abmelden nähme den Haken weg - Wechseln darf es nicht.");
        }

        [TestMethod]
        public async Task DecliningKeepsTheServer()
        {
            Schreibe(mitZweitem: true);
            UserPrompt.Current = new RecordingUserPrompt(answer: false);

            await ((AsyncRelayCommand)new MainViewModel().SwitchServerCommand).ExecuteAsync(null);

            Assert.AreEqual("https://quizzer.example.org", UserSettings.Load().ServerUrl);
            Assert.AreEqual(0, neustarts);
        }
    }
}
