using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.TestShared;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Views.GameViews;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>Der Countdown, der von selbst startet (M52), mit echtem Server und Telefonen.</summary>
    [TestClass]
    public class AntwortzeitUnitTests : SonderregelServerTestBasis
    {
        protected override int Port => TestPorts.Antwortzeit;

        private LocalBuzzer.Service.Base.LayoutStateManager Hub => serverVm!.BuzzerControlsViewModel!.BuzzerController!.StateManager;

        private async Task<TestableCurrentQuestionViewModel> OeffneMitZeitAsync(
            int sekunden, int? frage = null, QuestionType typ = QuestionType.Default, CellSpecialRule regel = CellSpecialRule.None, bool gespielt = false)
        {
            FrageEinrichten = q => q.AnswerSeconds = frage;
            ZelleEinrichten = z => z.SetDone(gespielt, DateTimeOffset.Now);
            FensterEinrichten = vm =>
            {
                world!.Game.AnswerSeconds = sekunden;
                vm.GameMasterViewModel = new GameMasterViewModel { Game = world.Game };
                return Task.CompletedTask;
            };

            return await OeffneAsync(regel, spieler: 2, typ: typ);
        }

        private static Task WeiterAsync(TestableCurrentQuestionViewModel vm) => vm.NextStepCommnad!.ExecuteAsync(null);

        private static async Task ZurFrageAsync(TestableCurrentQuestionViewModel vm)
        {
            await WeiterAsync(vm);
            Assert.IsTrue(vm.CurrentStep!.IsStart, "Der erste Schritt ist nicht der Startbildschirm - dann misst der Test nichts.");
            Assert.IsFalse(vm.Countdown!.Laeuft, "Die Zeit läuft, bevor die Frage lesbar ist.");
            await WeiterAsync(vm);
        }

        private async Task LaufeAbAsync(TestableCurrentQuestionViewModel vm, int sekunden)
        {
            vm.Countdown!.Weiter(DateTime.UtcNow.AddSeconds(sekunden + 1));
            Assert.IsTrue(await WarteAsync(() => Hub.ZeitAbgelaufen), "Die abgelaufene Zeit sperrt die Telefone nicht.");
        }

        [TestMethod]
        public async Task ItStartsWithTheQuestionLocksThePhonesAndANewHintOpensThemAgain()
        {
            var vm = await OeffneMitZeitAsync(20);
            await ZurFrageAsync(vm);
            Assert.IsTrue(vm.Countdown!.Laeuft, "Die Frage steht am Beamer, die Zeit läuft nicht.");
            Assert.AreEqual("20", vm.Countdown.Text);

            await LaufeAbAsync(vm, 20);

            await WeiterAsync(vm);
            Assert.IsTrue(vm.Countdown.Laeuft, "Der neue Hinweis bringt keine neue Zeit.");
            Assert.IsTrue(await WarteAsync(() => !Hub.ZeitAbgelaufen), "Mit dem neuen Hinweis bleiben die Telefone zu.");

            // Zurückblättern ist keine neue Gelegenheit.
            vm.StopCountdownCommand.Execute(null);
            await vm.BackStepCommnad!.ExecuteAsync(null);
            Assert.IsFalse(vm.Countdown.Laeuft, "Zurückblättern startet die Zeit neu.");
        }

        [TestMethod]
        public async Task ABuzzEndsItAndAResetRoundGetsTheFullTime()
        {
            var vm = await OeffneMitZeitAsync(20);
            await ZurFrageAsync(vm);

            await phones[0].InvokeAsync("Buzz");
            Assert.IsTrue(await WarteAsync(() => !vm.Countdown!.Laeuft), "Nach dem Buzzern läuft die Zeit weiter.");
            Assert.IsFalse(Hub.ZeitAbgelaufen, "Das Buzzern sperrt wegen der Zeit.");

            await WeiterAsync(vm);
            Assert.IsFalse(vm.Countdown!.Laeuft, "Die Zeit läuft, während jemand antwortet.");

            await ((AsyncRelayCommand)vm.BuzzerControlsViewModel!.ResetRoundCommand).ExecuteAsync(vm.CurrentBuzzerLayout);
            Assert.IsTrue(await WarteAsync(() => vm.Countdown.Laeuft), "Nach dem Zurücksetzen läuft keine Zeit.");
        }

        [TestMethod]
        public async Task TheAnswersOfAllEndItButNotACountdownByHand()
        {
            var vm = await OeffneMitZeitAsync(20, typ: QuestionType.Appreciate);
            await ZurFrageAsync(vm);
            await phones[0].InvokeAsync("SubmitInput", new { value = "1" });
            Assert.IsTrue(await WarteAsync(() => Karte(vm, 0).InputResult != null));
            Assert.IsTrue(vm.Countdown!.Laeuft, "Die Zeit endet nach der ersten Antwort.");

            await phones[1].InvokeAsync("SubmitInput", new { value = "2" });
            Assert.IsTrue(await WarteAsync(() => !vm.Countdown.Laeuft), "Alle haben geantwortet, die Zeit läuft weiter.");

            await ((AsyncRelayCommand)vm.BuzzerControlsViewModel!.ResetRoundCommand).ExecuteAsync(vm.CurrentBuzzerLayout);
            Assert.IsTrue(await WarteAsync(() => vm.Countdown.Laeuft), "Nach dem Zurücksetzen läuft keine Zeit.");
            vm.StartCountdownCommand.Execute("60");
            await phones[0].InvokeAsync("SubmitInput", new { value = "1" });
            await phones[1].InvokeAsync("SubmitInput", new { value = "2" });
            Assert.IsTrue(await WarteAsync(() => Karte(vm, 1).InputResult != null));
            await Task.Delay(300);
            Assert.IsTrue(vm.Countdown.Laeuft, "Die Abgaben beenden den Countdown der Spielleitung.");
        }

        [TestMethod]
        public async Task TheSolutionEndsIt()
        {
            var vm = await OeffneMitZeitAsync(20);
            await ZurFrageAsync(vm);
            Assert.IsTrue(vm.Countdown!.Laeuft);

            await vm.OpenStepCommand!.ExecuteAsync(vm.FinishStep);

            Assert.IsFalse(vm.Countdown.Laeuft, "Über der Auflösung läuft noch die Zeit.");
        }

        /// <summary>Sonderregel mit Vorphase: erst wenn die Frage auf den Telefonen liegt, läuft die Zeit - auch wenn sie schon am Beamer steht.</summary>
        [TestMethod]
        public async Task DuringAPrePhaseItWaitsForTheQuestion()
        {
            var vm = await OeffneMitZeitAsync(20, regel: CellSpecialRule.Stake);
            Assert.IsTrue(vm.VorphaseLaeuft, "Keine Vorphase - dann misst der Test nichts.");
            await ZurFrageAsync(vm);
            Assert.IsFalse(vm.Countdown!.Laeuft, "Die Zeit läuft in der Vorphase.");

            await vm.Regeln.SchliesseVorphaseAsync();

            Assert.IsTrue(await WarteAsync(() => vm.Countdown.Laeuft), "Nach der Vorphase läuft keine Zeit.");
        }

        [TestMethod]
        [DataRow(20, 0, false, DisplayName = "die Frage schaltet ab")]
        [DataRow(0, null, false, DisplayName = "keine Zeit am Spiel")]
        [DataRow(20, null, true, DisplayName = "schon gespielt")]
        public async Task WithoutATimeOrOnAPlayedCellNothingStarts(int spiel, int? frage, bool gespielt)
        {
            var vm = await OeffneMitZeitAsync(spiel, frage, gespielt: gespielt);
            await ZurFrageAsync(vm);

            Assert.IsFalse(vm.Countdown!.Laeuft);
        }
    }
}
