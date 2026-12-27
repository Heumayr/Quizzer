using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.Logic.Sicherung;
using Quizzer.Views.Sicherung;
using System.Windows;

namespace Quizzer.UnitTests.Views.Sicherung
{
    /// <summary>
    /// Die Karte „Sicherung" und der Halt vor dem Umbau der Datenbank (M82). Das Sichern selbst prüft
    /// <c>DatenbanksicherungUnitTests</c> gegen einen echten Server, hier geht es um Rückfragen und Reihenfolge.
    /// </summary>
    [TestClass]
    public class SicherungViewModelUnitTests
    {
        private static readonly DateTime Gestern = new(2026, 12, 26, 19, 4, 0);

        private readonly List<string> verlauf = [];
        private readonly List<Sicherungsdatei> dateien = [];
        private RecordingUserPrompt prompt = new();
        private Exception? anlegenScheitert;
        private Exception? zurueckholenScheitert;

        [TestInitialize]
        public void SetUp()
        {
            dateien.Add(new Sicherungsdatei("alt.bak", Gestern, Sicherungsanlass.Taeglich, 3 * 1048576));
            Sicherungswerk.Aktuell = new Sicherungswerk(() => true, () => [.. dateien.OrderByDescending(d => d.Zeitpunkt)], Anlegen, Zurueckholen);
            AppRestart.Current = () => verlauf.Add("Neustart");
            UserPrompt.Current = prompt;
        }

        [TestCleanup]
        public void TearDown()
        {
            Sicherungswerk.Reset();
            AppRestart.Reset();
            UserPrompt.Reset();
        }

        private Sicherungsdatei Anlegen(Sicherungsanlass anlass)
        {
            verlauf.Add("Anlegen " + anlass);

            if (anlegenScheitert != null)
                throw anlegenScheitert;

            var neu = new Sicherungsdatei("neu.bak", Gestern.AddDays(1), anlass, 1048576);
            dateien.Add(neu);
            return neu;
        }

        private void Zurueckholen(Sicherungsdatei datei)
        {
            verlauf.Add("Zurueckholen " + datei.Pfad);

            if (zurueckholenScheitert != null)
                throw zurueckholenScheitert;
        }

        private void Antworte(bool ja) => UserPrompt.Current = prompt = new RecordingUserPrompt(ja);

        [TestMethod]
        public async Task ABackupByHandIsOfferedAtOnce()
        {
            var vm = new SicherungViewModel();
            Assert.AreEqual("Zuletzt gesichert: 26. Dezember 2026, 19:04 Uhr", vm.Stand);
            Assert.AreEqual("26. Dezember 2026, 19:04 Uhr – automatisch, 3,0 MB", vm.Zeilen.Single().Text);

            await vm.SichernCommand.ExecuteAsync(null);

            CollectionAssert.AreEqual(new[] { "Anlegen VonHand" }, verlauf);
            Assert.AreEqual("neu.bak", vm.Ausgewaehlt!.Datei.Pfad);
            StringAssert.Contains(vm.Stand, "27. Dezember 2026");
        }

        [TestMethod]
        public async Task RestoringSavesTheCurrentStateFirstAndRestarts()
        {
            Antworte(true);
            var vm = new SicherungViewModel();

            await vm.ZurueckholenCommand.ExecuteAsync(null);

            StringAssert.Contains(prompt.Confirms.Single().Message, "26. Dezember 2026, 19:04 Uhr");
            CollectionAssert.AreEqual(new[] { "Anlegen VorZurueckholen", "Zurueckholen alt.bak", "Neustart" }, verlauf);
        }

        [TestMethod]
        public async Task ANoLeavesEverythingAlone()
        {
            Antworte(false);

            await new SicherungViewModel().ZurueckholenCommand.ExecuteAsync(null);

            Assert.IsEmpty(verlauf);
        }

        /// <summary>Scheitert das Zurückholen, bleibt der jetzige Stand - ein Neustart wäre dann nur Verwirrung.</summary>
        [TestMethod]
        public async Task AFailedRestoreIsReportedWithoutARestart()
        {
            Antworte(true);
            zurueckholenScheitert = new InvalidOperationException("Datei beschädigt");

            await new SicherungViewModel().ZurueckholenCommand.ExecuteAsync(null);

            StringAssert.Contains(prompt.Informs.Single().Message, "Datei beschädigt");
            Assert.DoesNotContain("Neustart", verlauf);
        }

        /// <summary>Lässt sich der jetzige Stand nicht sichern, entscheidet der Benutzer - ausdrücklich ein zweites Mal gefragt.</summary>
        [TestMethod]
        public async Task WithoutABackupOfTheCurrentStateItAsksAgain()
        {
            Antworte(true);
            anlegenScheitert = new InvalidOperationException("Platte voll");

            await new SicherungViewModel().ZurueckholenCommand.ExecuteAsync(null);

            Assert.HasCount(2, prompt.Confirms);
            StringAssert.Contains(prompt.Confirms[1].Message, "Platte voll");
            Assert.AreEqual("Neustart", verlauf[^1]);
        }

        [TestMethod]
        public void OnAnotherSqlServerThereIsNothingToPress()
        {
            Sicherungswerk.Aktuell = Sicherungswerk.Aktuell with { IstMoeglich = () => false };

            var vm = new SicherungViewModel();

            Assert.AreEqual(Visibility.Collapsed, vm.BedienungVisibility);
            Assert.IsEmpty(vm.Zeilen);
        }

        [TestMethod]
        public void BeforeARebuildOfTheDatabaseABackupIsMade()
        {
            Assert.IsTrue(Sicherungswerk.SichernVorAktualisierung(aktualisierungStehtAn: false));
            Assert.IsEmpty(verlauf, "Ohne Umbau braucht es keine zusätzliche Sicherung.");

            Assert.IsTrue(Sicherungswerk.SichernVorAktualisierung(aktualisierungStehtAn: true));
            CollectionAssert.AreEqual(new[] { "Anlegen VorAktualisierung" }, verlauf);
        }

        [TestMethod]
        public void ARebuildWithoutABackupNeedsAYes()
        {
            anlegenScheitert = new InvalidOperationException("Platte voll");

            Antworte(false);
            Assert.IsFalse(Sicherungswerk.SichernVorAktualisierung(aktualisierungStehtAn: true));

            Antworte(true);
            Assert.IsTrue(Sicherungswerk.SichernVorAktualisierung(aktualisierungStehtAn: true));
        }
    }
}
