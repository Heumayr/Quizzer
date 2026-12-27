using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Views.GameViews;
using Quizzer.Views.GameViews.Sub;
using System.IO;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>Die Siegerehrung am Beamer lässt sich als Bild speichern (M82).</summary>
    [TestClass]
    [DoNotParallelize]
    public class BeamerbildUnitTests
    {
        private readonly RecordingUserPrompt meldungen = new();
        private readonly Waehler waehler = new();
        private string ordner = string.Empty;

        [TestInitialize]
        public void SetUp()
        {
            ordner = Path.Combine(Path.GetTempPath(), "quizzer-beamerbild-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(ordner);
            UserPrompt.Current = meldungen;
            FilePicker.Current = waehler;
        }

        [TestCleanup]
        public void TearDown()
        {
            UserPrompt.Reset();
            FilePicker.Reset();
            Directory.Delete(ordner, recursive: true);
        }

        private static GameMasterViewModel Leiter(TestGameBuilder world)
        {
            var leiter = new GameMasterViewModel { Game = world.Game };
            leiter.StatsContext.GameMasterViewModel = leiter;
            leiter.StatsContext.Game = world.Game;
            return leiter;
        }

        /// <summary>Öffnet das Fenster für den Beamer, führt den Befehl aus und schließt es wieder.</summary>
        private static void Speichere(GameMasterViewModel leiter)
        {
            UiTestHost.Run(() => leiter.Ansicht.Beamer.OeffnenCommand.Execute(null));
            UiTestHost.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

            UiTestHost.Run(() =>
            {
                try
                {
                    Assert.IsTrue(Befehl(leiter).CanExecute(null));
                    Befehl(leiter).Execute(null);
                }
                finally
                {
                    leiter.Ansicht.Beamer.Fenster!.Close();
                }
            });
        }

        private static ICommand Befehl(GameMasterViewModel leiter) => leiter.Ansicht.Bild.SpeichernCommand;

        [TestMethod]
        public async Task ThePictureShowsWhatIsOnTheProjectorInFullSharpness()
        {
            await using var world = await TestGameBuilder.CreateAsync(normalStepCount: 1);
            world.Coordinate.IsDone = true;
            world.Game.Designation = "Silvester: 26/27";
            waehler.Ziel = Path.Combine(ordner, "bild.png");

            Speichere(Leiter(world));

            Assert.AreEqual($"Silvester_ 26_27 {DateTime.Now:yyyy-MM-dd} Sieger.png", waehler.Vorschlag);

            using var strom = File.OpenRead(waehler.Ziel);
            var bild = BitmapFrame.Create(strom, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            Assert.IsGreaterThanOrEqualTo(1920, bild.PixelWidth);

            var punkte = new byte[bild.PixelWidth * bild.PixelHeight * 4];
            bild.CopyPixels(punkte, bild.PixelWidth * 4, 0);
            Assert.IsGreaterThan(20, punkte.Distinct().Count(), "Das Bild ist einfarbig - vom Beamer ist nichts darauf.");
            Assert.IsEmpty(meldungen.Informations);
        }

        [TestMethod]
        public async Task TheSuggestedNameSaysWhichBoardItIs()
        {
            await using var world = await TestGameBuilder.CreateAsync(normalStepCount: 1);
            world.Coordinate.IsDone = true;
            var leiter = Leiter(world);
            leiter.StatsContext.ZeigeTafel(SiegerehrungTafel.Rueckblick);

            Speichere(leiter);

            Assert.EndsWith(" Rückblick.png", waehler.Vorschlag!);
            Assert.IsEmpty(Directory.GetFiles(ordner), "Abgebrochen heißt: nichts gespeichert.");
        }

        [TestMethod]
        public async Task APlaceThatCannotBeWrittenIsReported()
        {
            await using var world = await TestGameBuilder.CreateAsync(normalStepCount: 1);
            world.Coordinate.IsDone = true;
            waehler.Ziel = Path.Combine(ordner, "gibt-es-nicht", "bild.png");

            Speichere(Leiter(world));

            Assert.HasCount(1, meldungen.Informations);
        }

        /// <summary>Der Knopf steht nur da, wenn es etwas zu speichern gibt.</summary>
        [TestMethod]
        public async Task ItNeedsTheEndOfTheGameAndTheOpenWindow()
        {
            await using var world = await TestGameBuilder.CreateAsync(normalStepCount: 1);
            var leiter = Leiter(world);

            world.Coordinate.IsDone = true;
            Assert.IsFalse(Befehl(leiter).CanExecute(null), "Ohne Fenster am Beamer gibt es kein Bild.");

            UiTestHost.Run(() => leiter.Ansicht.Beamer.OeffnenCommand.Execute(null));
            world.Coordinate.IsDone = false;
            Assert.IsFalse(Befehl(leiter).CanExecute(null), "Mitten im Spiel steht der Knopf im Weg.");

            UiTestHost.Run(() => leiter.Ansicht.Beamer.Fenster!.Close());
        }

        private sealed class Waehler : IFilePicker
        {
            public string? Ziel { get; set; }

            public string? Vorschlag { get; private set; }

            public string? AskForSaveTarget(string titel, string vorschlag, string filter)
            {
                Vorschlag = vorschlag;
                return Ziel;
            }

            public string? AskForExistingFile(string titel, string filter) => null;

            public string? AskForFolder(string titel, string start) => null;
        }
    }
}
