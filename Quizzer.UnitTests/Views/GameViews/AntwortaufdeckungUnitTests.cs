using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.TestShared;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Views.GameViews;
using System.Text.Json;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>Die Antworten kommen mit dem Beamer aufs Telefon (M62), mit echtem Server und Telefonen.</summary>
    [TestClass]
    public class AntwortaufdeckungUnitTests : SonderregelServerTestBasis
    {
        protected override int Port => TestPorts.Antwortaufdeckung;

        private async Task<TestableCurrentQuestionViewModel> OeffneMitZeitAsync(
            QuestionType typ, CellSpecialRule regel = CellSpecialRule.None)
        {
            FensterEinrichten = vm =>
            {
                world!.Game.AnswerSeconds = 20;
                vm.GameMasterViewModel = new GameMasterViewModel { Game = world.Game };
                return Task.CompletedTask;
            };

            return await OeffneAsync(regel, spieler: 2, typ: typ);
        }

        private static Task WeiterAsync(TestableCurrentQuestionViewModel vm) => vm.NextStepCommnad!.ExecuteAsync(null);

        /// <summary>Mit „Weiter" bis zur Frage, danach so viele Antworten - gleich, welcher Schritt nach dem Öffnen steht.</summary>
        private static async Task BlaettereAsync(TestableCurrentQuestionViewModel vm, int antworten)
        {
            for (var i = 0; i < 2 && vm.CurrentStep is not { IsQuestionOnly: true }; i++)
                await WeiterAsync(vm);

            Assert.IsTrue(vm.CurrentStep!.IsQuestionOnly, "Am Beamer steht nicht die Frage - dann misst der Test nichts.");

            for (var i = 0; i < antworten; i++)
                await WeiterAsync(vm);
        }

        private static Task ZurueckgesetztAsync(TestableCurrentQuestionViewModel vm)
            => ((AsyncRelayCommand)vm.BuzzerControlsViewModel!.ResetRoundCommand).ExecuteAsync(vm.CurrentBuzzerLayout);

        /// <summary>Die Tasten, die das Telefon gerade kennt.</summary>
        private string Tasten(int telefon)
            => Stand(telefon)?.LayoutInfo is JsonElement info && info.TryGetProperty("keysAndDesignations", out var tasten)
                ? string.Concat(tasten.EnumerateObject().Select(t => t.Name).Order())
                : "-";

        private async Task ErwarteAsync(string tasten, string satz)
            => Assert.IsTrue(await WarteAsync(() => Tasten(0) == tasten && Tasten(1) == tasten), $"{satz} Da steht: {Tasten(0)} / {Tasten(1)}.");

        [TestMethod]
        [DataRow(QuestionType.MultipleChoice)]
        [DataRow(QuestionType.Ordering)]
        [DataRow(QuestionType.TrueFalse)]
        [DataRow(QuestionType.Matching)]
        public async Task ThePhonesFollowTheBeamer(QuestionType typ)
        {
            var vm = await OeffneMitZeitAsync(typ);
            await ErwarteAsync("", "Beim Öffnen kennt das Telefon schon Antworten.");

            await BlaettereAsync(vm, 0);
            await WeiterAsync(vm);
            await ErwarteAsync("A", "Die erste Antwort steht am Beamer.");
            await WeiterAsync(vm);
            await ErwarteAsync("AB", "Die zweite Antwort steht am Beamer.");

            await vm.BackStepCommnad!.ExecuteAsync(null);
            await ZurueckgesetztAsync(vm);
            await ErwarteAsync("AB", "Zurückblättern und Zurücksetzen nehmen eine gezeigte Antwort weg.");
        }

        [TestMethod]
        public async Task TheFirstAnswerCanBeChosenAtOnce()
        {
            var vm = await OeffneMitZeitAsync(QuestionType.MultipleChoice);
            await BlaettereAsync(vm, 1);
            await ErwarteAsync("A", "Die erste Antwort steht am Beamer.");

            await phones[0].InvokeAsync("SelectionResults", new { selectedKeys = new[] { "B" } });
            await phones[1].InvokeAsync("SelectionResults", new { selectedKeys = new[] { "A" } });

            Assert.IsTrue(await WarteAsync(() => Karte(vm, 1).SelectionResult?.SelectedKeys is ["A"]), "Die erste Antwort lässt sich nicht wählen.");
            Assert.IsNull(Karte(vm, 0).SelectionResult, "Eine verdeckte Antwort kam an.");
        }

        [TestMethod]
        public async Task TheTimeStartsWithTheLastAnswer()
        {
            var vm = await OeffneMitZeitAsync(QuestionType.MultipleChoice);
            await BlaettereAsync(vm, 2);
            Assert.IsFalse(vm.Countdown!.Laeuft, "Die Zeit läuft, bevor alle Antworten stehen.");
            await ZurueckgesetztAsync(vm);
            Assert.IsFalse(vm.Countdown.Laeuft, "Zurücksetzen startet die Zeit vor der letzten Antwort.");

            await WeiterAsync(vm);
            Assert.IsTrue(vm.Countdown.Laeuft, "Alle Antworten stehen, die Zeit läuft nicht.");

            vm.StopCountdownCommand.Execute(null);
            await vm.BackStepCommnad!.ExecuteAsync(null);
            Assert.IsFalse(vm.Countdown.Laeuft, "Zurückblättern startet die Zeit neu.");
        }

        /// <summary>Mit Vorphase steht die Frage womöglich schon halb am Beamer, wenn sie auf die Telefone kommt.</summary>
        [TestMethod]
        public async Task AfterAPrePhaseThePhonesGetWhatTheBeamerAlreadyShows()
        {
            var vm = await OeffneMitZeitAsync(QuestionType.MultipleChoice, CellSpecialRule.Stake);
            Assert.IsTrue(vm.VorphaseLaeuft, "Keine Vorphase - dann misst der Test nichts.");
            await BlaettereAsync(vm, 2);

            await vm.Regeln.SchliesseVorphaseAsync();
            await ErwarteAsync("AB", "Zwei Antworten stehen am Beamer.");
        }
    }
}
