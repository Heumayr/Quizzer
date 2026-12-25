using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.UnitTests.PlayThrough;
using static Quizzer.Views.GameViews.Sub.PlayerResultContext;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>
    /// P13-2 (Durchsicht M37): was der Hub vor „Runde wiederholen“ angenommen hat, wartet noch auf den Oberflächen-Thread und
    /// kommt erst danach an. Wie P12-1 bei Schätzung und Tasten darf es in der neuen Runde nicht zählen - weder eine
    /// Einzelabgabe noch das Ende der verworfenen Runde. Das Ende einer <b>gültigen</b> Runde zählt weiter, auch wenn die
    /// nächste schon läuft.
    /// </summary>
    public partial class ReaktionSpielleiterUnitTests
    {
        private readonly ZurueckgehaltenerUiInvoker ui = new();

        /// <summary>Hält die Oberfläche an, bis <paramref name="wartend"/> Aufträge dort warten, führt <paramref name="spielleitung"/> aus und gibt dann frei.</summary>
        private async Task ErstDannLesenAsync(int wartend, Func<Task> abgaben, Func<Task> spielleitung)
        {
            ui.Halte = true;
            await abgaben();
            Assert.IsTrue(await WarteAsync(() => ui.Wartend >= wartend), $"Bei der Oberfläche warten nur {ui.Wartend} Aufträge - der Test misst nichts.");

            // Die Spielleitung handelt auf dem Oberflächen-Thread selbst - das wartet nicht hinter den Abgaben.
            ui.Halte = false;
            await spielleitung();
            await ui.GibFreiAsync();
        }

        [TestMethod]
        public async Task ASubmissionFromBeforeTheRepeatDoesNotCountInTheNewRun()
        {
            ViewCommonBase.UiInvokerOverride = () => ui; // vor dem Öffnen: jedes ViewModel merkt sich seinen; TearDown stellt zurück
            var vm = await OeffneMinispielAsync(MinigameKind.TapSprint, f => f.DurationSeconds = 5);
            await vm.Minispielsteuerung.StartMinispielRundeAsync();

            await ErstDannLesenAsync(1, () => StandAsync(1, 16, 1000), vm.Minispielsteuerung.WiederholeMinispielRundeAsync);

            StringAssert.Contains(vm.Reaktion.Kopfzeile, "Tippsprint läuft");
            Assert.IsTrue(vm.Reaktion.Zeilen.All(z => z.Zeit == "0 Tipps"),
                "Der Stand der verworfenen Runde steht im neuen Rennen: " + string.Join(", ", vm.Reaktion.Zeilen.Select(z => z.Zeit)));
        }

        [TestMethod]
        public async Task TheEndOfARepeatedRunIsNotRated()
        {
            ViewCommonBase.UiInvokerOverride = () => ui; // vor dem Öffnen: jedes ViewModel merkt sich seinen; TearDown stellt zurück
            var vm = await OeffneMinispielAsync(MinigameKind.TapSprint, f => f.DurationSeconds = 5);
            await vm.Minispielsteuerung.StartMinispielRundeAsync();

            await ErstDannLesenAsync(3, async () =>
            {
                await StandAsync(1, 40, 5000, ende: true);
                await StandAsync(0, 52, 5000, ende: true);
            }, vm.Minispielsteuerung.WiederholeMinispielRundeAsync);

            StringAssert.Contains(vm.Reaktion.Kopfzeile, "Tippsprint läuft", "Das Ergebnis der verworfenen Runde steht über der neuen.");
            Assert.AreEqual(ScoreSuggestion.None, KarteVon(vm, 0).Suggestion, "Die verworfene Runde macht einen Vorschlag.");
            Assert.AreEqual(0, vm.ShowResultWindowCalls, "Das Bewertungsfenster geht für die verworfene Runde auf.");
        }

        [TestMethod]
        public async Task TheEndOfAValidRoundCountsEvenIfTheNextOneRuns()
        {
            ViewCommonBase.UiInvokerOverride = () => ui; // vor dem Öffnen: jedes ViewModel merkt sich seinen; TearDown stellt zurück
            var vm = await OeffneReaktionAsync(runden: 2);
            await vm.Minispielsteuerung.StartMinispielRundeAsync();

            await ErstDannLesenAsync(3, async () =>
            {
                await AbgebenAsync(0, new { falseStart = false, milliseconds = 300 });
                await AbgebenAsync(1, new { falseStart = false, milliseconds = 250 });
            }, vm.Minispielsteuerung.StartMinispielRundeAsync);

            Assert.AreEqual(ScoreSuggestion.Right, KarteVon(vm, 1).Suggestion, "Die gültige Runde ging verloren, weil die nächste schon lief.");
        }
    }
}
