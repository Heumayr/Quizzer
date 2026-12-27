using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Views.GameViews;

namespace Quizzer.UnitTests.PlayThrough
{
    /// <summary>
    /// M82: gewertet, aber nicht abgeschlossen - beim Schließen fragt das Fenster, ob die Zelle erledigt ist. Vorher stand sie
    /// wortlos wieder offen im Raster.
    /// </summary>
    [TestClass]
    public class AbschlussfrageUnitTests
    {
        private RecordingUserPrompt prompt = null!;

        [TestInitialize]
        public void SetUp() => TestEnvironment.ClearSwallowedExceptions();

        [TestCleanup]
        public void TearDown() => UserPrompt.Reset();

        /// <summary>Öffnet die Frage, wertet auf Wunsch und schließt sie - in der Reihenfolge des Fensters.</summary>
        private async Task<(bool Erledigt, int Punkte)> SpieleAsync(bool antwort, Func<CurrentQuestionViewModel, Task> tun)
        {
            UserPrompt.Current = prompt = new RecordingUserPrompt(antwort);

            await using var world = await TestGameBuilder.CreateAsync(normalStepCount: 1);
            var vm = new TestableCurrentQuestionViewModel { Coordinate = world.Coordinate, SchliessenBucht = true };
            await vm.LoadForTestAsync();
            await tun(vm);

            vm.Abschluss.Stelle();
            await vm.ClosedForTestAsync();
            TestEnvironment.ThrowIfAnythingWasSwallowed();

            using var zellen = new GameGridCoordinatesController();
            using var ergebnisse = new QuestionResultsController();
            var gespeichert = await zellen.GetAsync(world.Coordinate.Id);
            var punkte = (await ergebnisse.GetAllResultsForCoordinate(world.Coordinate.Id) ?? []).Sum(r => r.FinalScore);

            return (gespeichert!.IsDone, punkte);
        }

        private static Task WerteRichtig(CurrentQuestionViewModel vm)
        {
            vm.PlayersResultViewModel!.PlayerResultContextList[0].RightSuggestionCommand.Execute(null);
            return Task.CompletedTask;
        }

        private int Fragen => prompt.Confirmations.Count(c => c == "Zelle abschließen");

        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task ARatedButOpenCellIsAskedAbout(bool antwort)
        {
            var (erledigt, punkte) = await SpieleAsync(antwort, WerteRichtig);

            Assert.AreEqual(1, Fragen);
            Assert.AreEqual(antwort, erledigt, "Die Zelle steht anders in der Datenbank, als geantwortet wurde.");
            Assert.IsTrue(punkte > 0, "Die Bewertung selbst bucht das Schließen so oder so.");
        }

        /// <summary>Auch wer im Bewertungsfenster nur „Speichern“ gedrückt hat, wird gefragt.</summary>
        [TestMethod]
        public async Task SavedPointsCountAsRated()
        {
            var (erledigt, _) = await SpieleAsync(antwort: true, async vm =>
            {
                await WerteRichtig(vm);
                Assert.IsTrue(await vm.PlayersResultViewModel!.TrySaveAsync());
            });

            Assert.AreEqual(1, Fragen);
            Assert.IsTrue(erledigt);
        }

        [TestMethod]
        public async Task LookingAtAQuestionAsksNothing()
        {
            var (erledigt, _) = await SpieleAsync(antwort: true, _ => Task.CompletedTask);

            Assert.AreEqual(0, Fragen);
            Assert.IsFalse(erledigt, "Ansehen schließt keine Zelle ab.");
        }

        [TestMethod]
        public async Task AFinishedCellAsksNothing()
        {
            await SpieleAsync(antwort: false, async vm =>
            {
                await WerteRichtig(vm);
                await ((AsyncRelayCommand)vm.PlayersResultViewModel!.SaveIsDoneFinishStateCommand).ExecuteAsync(null);
            });

            Assert.AreEqual(0, Fragen, "Wer gerade abgeschlossen hat, wird nicht noch einmal gefragt.");
        }

        /// <summary>Das echte Fenster stellt die Frage beim Schließen - sonst liefen alle Prüfungen oben am Programm vorbei.</summary>
        [TestMethod]
        public async Task TheWindowAsksWhenItCloses()
        {
            UserPrompt.Current = prompt = new RecordingUserPrompt(answer: false);

            await using var world = await TestGameBuilder.CreateAsync(normalStepCount: 1);

            await UiTestHost.Dispatcher.InvokeAsync(async () =>
            {
                var vm = new CurrentQuestionViewModel { Coordinate = world.Coordinate };
                var fenster = new QuestionMasterView { DataContext = vm, ShowInTaskbar = false };

                fenster.Show();

                for (var i = 0; i < 200 && vm.PlayersResultViewModel is not { PlayerResultContextList.Count: > 0 }; i++)
                    await Task.Delay(50);

                await WerteRichtig(vm);
                fenster.Close();
                await vm.ClosedTask;
            }).Task.Unwrap();

            Assert.AreEqual(1, Fragen, "Das Fenster ging zu, ohne zu fragen.");
        }
    }
}
