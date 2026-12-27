using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Logic.Ki;
using Quizzer.Server;
using System.IO;

namespace Quizzer.UnitTests.Views
{
    /// <summary>M71: welche KI die Oberfläche fragt - hier ohne Server.</summary>
    [TestClass]
    public class KiZugangUnitTests
    {
        private string ordner = null!;

        [TestInitialize]
        public void SetUp()
        {
            ordner = Path.Combine(Path.GetTempPath(), "quizzer-ki-" + Guid.NewGuid().ToString("N"));
            UserSettings.UseFolderForTests(ordner);
        }

        [TestCleanup]
        public void TearDown()
        {
            UserSettings.UseFolderForTests(null);
            if (Directory.Exists(ordner))
                Directory.Delete(ordner, recursive: true);
        }

        [TestMethod]
        public async Task WithoutServerTheButtonsAppearOnceClaudeCodeIsSwitchedOn()
        {
            Assert.IsFalse(KiZugang.Moeglich);
            Assert.AreEqual(KiZugang.NichtEingerichtet, (await KiZugang.StatusAsync()).Grund);

            _ = new ClaudeCodeEinstellungen { Aktiv = true, Modell = " sonnet " };

            Assert.IsTrue(KiZugang.Moeglich);
            Assert.AreEqual("sonnet", UserSettings.Load().ClaudeCode!.Modell);
            Assert.AreEqual("sonnet", new ClaudeCodeEinstellungen().Modell);
        }

        [TestMethod]
        public async Task AMissingProgramIsSaidBeforeAndDuringTheRequest()
        {
            UserSettings.SaveClaudeCode(new(true, "opus", Path.Combine(ordner, "weg.exe")));

            var status = await KiZugang.StatusAsync();
            Assert.IsFalse(status.Verfuegbar);
            Assert.AreEqual(KiZugang.NichtGefunden, status.Grund);
            Assert.IsNull(status.VerbleibendHeute);

            var fehler = await Assert.ThrowsExactlyAsync<KiFehler>(() => KiZugang.EntwurfAsync(new KiEntwurfAnfrage { Thema = "Alpen" }));
            Assert.AreEqual(KiZugang.NichtGefunden, fehler.Message);
            Assert.IsTrue(KiZugang.IstMeldung(fehler));

            var hilfe = await Assert.ThrowsExactlyAsync<KiFehler>(() => KiZugang.HilfeAsync(new KiHilfeAnfrage { Art = KiHilfeArt.Themen }));
            Assert.AreEqual(KiZugang.NichtGefunden, hilfe.Message);
        }

        [TestMethod]
        public void OnlyALimitIsMentioned()
        {
            Assert.AreEqual(string.Empty, KiZugang.Rest(null));
            StringAssert.Contains(KiZugang.Rest(5), "5 Aufrufe");
        }
    }
}
