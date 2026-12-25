using LocalBuzzer.Service.Base;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Quizzer.LogicUnitTests.LocalBuzzer.Base
{
    /// <summary>AP19: ob QR-Codes und angemeldete Telefone einen Neustart überstehen und was bei kaputter Datei geschieht.</summary>
    [TestClass]
    public sealed class BuzzerAccessKeysUnitTests
    {
        private static readonly Guid Spieler = Guid.Parse("11111111-2222-3333-4444-555555555555");

        private string ordner = null!;

        private string Datei => Path.Combine(ordner, "buzzer-geheimnis.bin");

        [TestInitialize]
        public void Anlegen() => ordner = Path.Combine(Path.GetTempPath(), "quizzer-schluessel-" + Guid.NewGuid().ToString("N"));

        [TestCleanup]
        public void Aufraeumen()
        {
            if (Directory.Exists(ordner))
                Directory.Delete(ordner, recursive: true);
        }

        [TestMethod]
        public void ARestartKeepsTheKeys()
        {
            var vorher = BuzzerAccessKeys.LadeOderErzeuge(ordner);
            var nachher = BuzzerAccessKeys.LadeOderErzeuge(ordner);

            Assert.AreEqual(vorher.SchluesselFuer(Spieler), nachher.SchluesselFuer(Spieler), "Nach dem Neustart gelten die QR-Codes nicht mehr.");
            Assert.AreNotEqual(vorher.SchluesselFuer(Spieler), BuzzerAccessKeys.Fluechtig().SchluesselFuer(Spieler), "Der Schlüssel hängt nicht am Geheimnis.");
        }

        [TestMethod]
        public void ATooShortFileIsReplacedForGood()
        {
            Directory.CreateDirectory(ordner);
            File.WriteAllBytes(Datei, new byte[31]);

            var ersetzt = BuzzerAccessKeys.LadeOderErzeuge(ordner);

            Assert.AreEqual(32, File.ReadAllBytes(Datei).Length);
            Assert.AreEqual(ersetzt.SchluesselFuer(Spieler), BuzzerAccessKeys.LadeOderErzeuge(ordner).SchluesselFuer(Spieler));
        }

        /// <summary>Der Ordner liegt „unter" einer Datei und lässt sich deshalb nirgends anlegen - auch nicht als Administrator.</summary>
        [TestMethod]
        public void AnUnwritableFolderStillYieldsWorkingKeys()
        {
            Directory.CreateDirectory(ordner);
            var datei = Path.Combine(ordner, "datei");
            File.WriteAllText(datei, string.Empty);

            var schluessel = BuzzerAccessKeys.LadeOderErzeuge(Path.Combine(datei, "unterordner"));

            var spieler = new[] { new { Id = Spieler } };
            Assert.IsNotNull(schluessel.FindeSchluessel(schluessel.SchluesselFuer(Spieler), spieler, s => s.Id));
        }
    }
}
