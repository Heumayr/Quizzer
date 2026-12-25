using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Views.GameViews;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>
    /// Die Beratungszeit (R5-5): sie läuft ab dem ersten Inhaltsschritt - auf dem Startbildschirm steht am Beamer nur die
    /// Fragenart - und endet früh, wenn alle Sprecher abgegeben haben.
    /// </summary>
    public partial class TeamberatungUnitTests
    {
        /// <summary>Teamberatung mit Beratungszeit, Spielfenster samt Countdown; die Frage ist offen, der Beamer zeigt noch nichts.</summary>
        private async Task<TestableCurrentQuestionViewModel> OeffneMitBeratungszeitAsync(int sekunden, QuestionType typ = QuestionType.Default)
        {
            beratungszeit = sekunden;
            FensterEinrichten = vm =>
            {
                vm.GameMasterViewModel = new GameMasterViewModel { Game = world!.Game };
                return Task.CompletedTask;
            };

            return await OeffneTeamberatungAsync(typ: typ);
        }

        /// <summary>Zwei Schritte weiter: erst der Startbildschirm (nur die Fragenart), dann der Fragebildschirm.</summary>
        private static async Task ZurFrageAsync(TestableCurrentQuestionViewModel vm)
        {
            await vm.NextStepCommnad!.ExecuteAsync(null);
            Assert.IsTrue(vm.CurrentStep?.IsStart == true, "Der erste Schritt ist nicht der Startbildschirm - dann misst der Test nichts.");
            Assert.IsFalse(vm.Countdown!.Laeuft, "Die Beratungszeit läuft, während der Beamer nur die Fragenart zeigt.");

            await vm.NextStepCommnad.ExecuteAsync(null);
        }

        [TestMethod]
        public async Task TheCouncilTimeStartsWhenTheQuestionIsReadable()
        {
            var vm = await OeffneMitBeratungszeitAsync(5);
            Assert.IsFalse(vm.Countdown!.Laeuft, "Die Beratungszeit läuft ab dem Öffnen.");

            await ZurFrageAsync(vm);

            Assert.IsTrue(vm.Countdown.Laeuft, "Die Beratungszeit läuft nicht, obwohl die Frage am Beamer steht.");
            Assert.IsFalse(vm.CurrentStep!.IsStart);
        }

        /// <summary>M62: blättert die Frage Antworten auf, ginge deren Vorlesen sonst von der Beratung ab.</summary>
        [TestMethod]
        public async Task WithKeysTheCouncilTimeStartsWithTheLastAnswer()
        {
            var vm = await OeffneMitBeratungszeitAsync(30, QuestionType.MultipleChoice);
            await ZurFrageAsync(vm);
            await vm.NextStepCommnad!.ExecuteAsync(null);
            Assert.IsFalse(vm.Countdown!.Laeuft, "Die Beratungszeit läuft, bevor alle Antworten stehen.");

            await ZeigeAntwortenAsync(vm);
            Assert.IsTrue(vm.Countdown.Laeuft, "Alle Antworten stehen, die Beratungszeit läuft nicht.");
        }

        [TestMethod]
        public async Task TheCouncilTimeEndsWhenAllSpeakersHaveAnswered()
        {
            var vm = await OeffneMitBeratungszeitAsync(30);
            await ZurFrageAsync(vm);
            Assert.IsTrue(vm.Countdown!.Laeuft, "Die Beratungszeit läuft nicht - dann misst der Test nichts.");

            await phones[0].InvokeAsync("SubmitInput", new { value = "Paris" });
            Assert.IsTrue(await WarteAsync(() => Karte(vm, 0).InputResult?.Value == "Paris"), "Die Antwort von Rot kam nicht an.");
            Assert.IsTrue(vm.Countdown.Laeuft, "Die Beratungszeit endet, bevor alle Sprecher abgegeben haben.");

            await phones[2].InvokeAsync("SubmitInput", new { value = "Rom" });

            Assert.IsTrue(await WarteAsync(() => !vm.Countdown.Laeuft), "Alle Sprecher haben abgegeben, die Beratungszeit läuft weiter.");
            Assert.IsFalse(Hub.ZeitAbgelaufen, "Das frühe Ende sperrt wegen der Zeit.");
        }

        /// <summary>P4-2: startet die Spielleitung während der Beratung ihren eigenen Countdown, endet er nicht mit der letzten Abgabe.</summary>
        [TestMethod]
        public async Task ACountdownStartedByHandSurvivesTheLastAnswer()
        {
            var vm = await OeffneMitBeratungszeitAsync(30);
            await ZurFrageAsync(vm);
            vm.StartCountdownCommand.Execute("60");

            await phones[0].InvokeAsync("SubmitInput", new { value = "Paris" });
            await phones[2].InvokeAsync("SubmitInput", new { value = "Rom" });
            Assert.IsTrue(await WarteAsync(() => Karte(vm, 2).InputResult?.Value == "Rom"), "Die letzte Antwort kam nicht an.");
            await Task.Delay(300);

            Assert.IsTrue(vm.Countdown!.Laeuft, "Der Countdown der Spielleitung endet mit der Beratung.");
        }

        /// <summary>
        /// P2-2: nach „Runde zurücksetzen" läuft die Beratungszeit neu. Der Hub hebt dabei die Zeitsperre auf - ohne neue Uhr
        /// wären die Telefone ohne Zeit offen.
        /// </summary>
        [TestMethod]
        public async Task AfterResettingTheRoundTheCouncilTimeRunsAgain()
        {
            var vm = await OeffneMitBeratungszeitAsync(1);
            await ZurFrageAsync(vm);
            vm.Countdown!.Weiter(DateTime.UtcNow.AddSeconds(1.5));
            Assert.IsTrue(await WarteAsync(() => Hub.ZeitAbgelaufen), "Die Beratungszeit sperrt nicht - dann misst der Test nichts.");

            await ((AsyncRelayCommand)vm.BuzzerControlsViewModel!.ResetRoundCommand).ExecuteAsync(vm.CurrentBuzzerLayout);
            Assert.IsFalse(Hub.ZeitAbgelaufen, "Das Zurücksetzen hebt die Zeitsperre nicht auf - dann misst der Test nichts.");

            Assert.IsTrue(vm.Countdown.Laeuft, "Nach dem Zurücksetzen sind die Telefone ohne Uhr offen.");
            vm.Countdown.Weiter(DateTime.UtcNow.AddSeconds(1.5));
            Assert.IsTrue(await WarteAsync(() => Hub.ZeitAbgelaufen), "Die neue Beratungszeit sperrt die Telefone nicht.");
        }
    }
}
