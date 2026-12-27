using LocalBuzzer.Service.Base;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels;

namespace Quizzer.LogicUnitTests.LocalBuzzer
{
    /// <summary>Der Buzzer-Server meldet Warnungen und Fehler ins Fehlerprotokoll, sein Alltagsgeplauder nicht (M82).</summary>
    [TestClass]
    public class ProtokollanbieterUnitTests
    {
        private string ordner = string.Empty;

        [TestInitialize]
        public void SetUp()
        {
            ordner = Path.Combine(Path.GetTempPath(), "quizzer-anbieter-" + Guid.NewGuid());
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
        public void OnlyWarningsAndErrorsReachTheFile()
        {
            using var anbieter = new Protokollanbieter();
            var schreiber = anbieter.CreateLogger("Hub");

            schreiber.LogInformation("Verbindung {Nummer} offen", 7);
            Assert.IsFalse(Directory.Exists(Fehlerprotokoll.Ordner), "Eine Auskunft gehört nicht ins Fehlerprotokoll.");

            schreiber.LogError(new InvalidOperationException("Kein Spiel"), "Aufruf {Name} gescheitert", "Buzz");

            var text = File.ReadAllText(Directory.GetFiles(Fehlerprotokoll.Ordner).Single());
            StringAssert.Contains(text, "[Buzzer-Server] Hub: Aufruf Buzz gescheitert");
            StringAssert.Contains(text, "Kein Spiel");
        }
    }
}
