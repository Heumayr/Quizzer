using LocalBuzzer.Service.Base.States.Minispiele;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Questions.Minispiele;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Views.GameViews.Minispiele;
using Quizzer.Views.GameViews.Sub;
using System.Windows;
using static Quizzer.Views.GameViews.Sub.PlayerResultContext;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>Die Partyspiele beim Spielleiter (M53), auf demselben Pruefstand wie die Reaktion: was der Beamer zeigt und was er verschweigt.</summary>
    public partial class ReaktionSpielleiterUnitTests
    {
        private static readonly TimeSpan NachDemCountdown = TimeSpan.FromSeconds(3 + 1);

        private (MinigameState Spiel, StellbareUhr Uhr) MitUhr()
        {
            var spiel = serverVm!.BuzzerControlsViewModel!.MinigameState!;
            var uhr = new StellbareUhr();
            spiel.Uhr = uhr;
            return (spiel, uhr);
        }

        private static string Beamer(TestableCurrentQuestionViewModel vm)
            => string.Join("|", vm.Reaktion.Zeilen.Select(z => z.Name + " " + z.Zeit).Prepend(vm.Reaktion.Kopfzeile).Concat(vm.Reaktion.Aufloesung));

        private static PlayerResultContext Karte(TestableCurrentQuestionViewModel vm, Guid spieler)
            => vm.PlayersResultViewModel!.PlayerResultContextList.Single(k => k.Player.Id == spieler);

        private static async Task WarteAufAsync(Func<bool> bedingung, TestableCurrentQuestionViewModel vm)
            => Assert.IsTrue(await WarteAsync(bedingung), "Am Beamer steht: " + Beamer(vm));

        [TestMethod]
        public async Task ThePictureGrowsOnTheBeamerAndTheTermStaysWithTheMaster()
        {
            var vm = await OeffneMinispielAsync(MinigameKind.Drawing, f => f.Rounds = 1, ausloeser: 0);
            var (_, uhr) = MitUhr();

            await vm.Minispielsteuerung.StartMinispielRundeAsync();
            StringAssert.Contains(vm.Minispielsteuerung.Erklaerbaer.ErklaerbaerBegriff, "Hinweis 1");
            Assert.AreEqual(Visibility.Visible, vm.Minispielsteuerung.Erklaerbaer.ErklaerbaerVisibility, "„Verraten“ fehlt.");
            Assert.IsFalse(Beamer(vm).Contains("Hinweis"), "Am Beamer steht der Begriff.");
            var blatt = vm.Reaktion.Zeichnung!;

            uhr.Vor(NachDemCountdown);
            await AbgebenAsync(0, new { stroke = 1, color = 2, width = 1, points = new[] { 10, 10, 200, 200 } }, MinigameKind.Drawing);
            await AbgebenAsync(0, new { stroke = 2, color = 0, width = 0, points = new[] { 5, 5 } }, MinigameKind.Drawing);
            await WarteAufAsync(() => blatt.Linien.Count == 2, vm);

            await AbgebenAsync(0, new { undo = true }, MinigameKind.Drawing);
            await WarteAufAsync(() => blatt.Linien.Count == 1, vm);

            await AbgebenAsync(1, new { guess = "hinweis 1" }, MinigameKind.Drawing);
            await WarteAufAsync(() => vm.Reaktion.Kopfzeile.Contains("hat „Hinweis 1“ erraten"), vm);
            Assert.AreSame(blatt, vm.Reaktion.Zeichnung, "Nach der Runde ist das Bild weg.");
            Assert.AreEqual(ScoreSuggestion.Correction, Karte(vm, world!.Players[0].Id).Suggestion, "Der Maler geht leer aus.");
            StringAssert.Contains(Karte(vm, world.Players[1].Id).Grund!, "Montagsmaler");
        }

        [TestMethod]
        public async Task TheBeamerNamesTheImpostorOnlyAfterTheVote()
        {
            var vm = await OeffneMinispielAsync(MinigameKind.Impostor, f => f.DurationSeconds = 60, spielerzahl: 3);
            var (spiel, uhr) = MitUhr();
            var spieler = world!.Players;
            var gemeldet = new List<string>();
            vm.Minispielsteuerung.Hochstapler.PropertyChanged += (_, e) => gemeldet.Add(e.PropertyName!);
            StringAssert.Contains(vm.Minispielsteuerung.Hochstapler.HochstaplerText, "erscheint hier");

            await vm.Minispielsteuerung.StartMinispielRundeAsync();
            CollectionAssert.Contains(gemeldet, nameof(HochstaplerHilfe.HochstaplerText), "Das Fenster liest den Text nach dem Start nicht neu.");
            uhr.Vor(NachDemCountdown);
            var h = spieler.FindIndex(p => ((ImpostorClientInfo)((MinigameClientInfo)spiel.InfoFor(p)).KindInfo!).IsImpostor);
            var name = spieler[h].CalculatedDisplayName;
            var hilfe = vm.Minispielsteuerung.Hochstapler;

            Assert.AreEqual(Visibility.Visible, hilfe.HochstaplerVisibility);
            StringAssert.Contains(hilfe.HochstaplerText, $"{name} ist der Hochstapler", "Der Spielleiter erfaehrt es nicht gleich.");
            StringAssert.Contains(hilfe.HochstaplerText, "Hinweis 1");
            Assert.IsFalse(Beamer(vm).Contains("Hinweis") || vm.Reaktion.Kopfzeile.Contains(name), "Am Beamer steht das Geheimnis.");

            for (var i = 0; i < 3; i++)
                await AbgebenAsync(i, new { ready = true }, MinigameKind.Impostor);
            await WarteAufAsync(() => vm.Reaktion.Kopfzeile.Contains("gleich wird abgestimmt"), vm);

            await vm.Minispielsteuerung.StartMinispielRundeAsync();
            StringAssert.Contains(vm.Reaktion.Kopfzeile, "Phase 2");
            uhr.Vor(NachDemCountdown);

            var andere = Enumerable.Range(0, 3).Where(i => i != h).ToList();
            await AbgebenAsync(andere[0], new { suspect = spieler[h].Id }, MinigameKind.Impostor);
            await WarteAufAsync(() => vm.Reaktion.Zeilen.Count(z => z.Zeit.Contains("abgestimmt")) == 1, vm);
            Assert.IsFalse(vm.Reaktion.Kopfzeile.Contains(name) || Beamer(vm).Contains("Hinweis"), "Waehrend der Wahl verraet der Beamer etwas.");

            await AbgebenAsync(andere[1], new { suspect = spieler[h].Id }, MinigameKind.Impostor);
            await AbgebenAsync(h, new { suspect = spieler[andere[0]].Id }, MinigameKind.Impostor);
            await WarteAufAsync(() => vm.Reaktion.Kopfzeile.Contains($"{name} war der Hochstapler – entlarvt!"), vm);

            Assert.AreEqual(ScoreSuggestion.Correction, Karte(vm, spieler[andere[0]].Id).Suggestion);
            Assert.AreNotEqual(ScoreSuggestion.Correction, Karte(vm, spieler[h].Id).Suggestion, "Der Entlarvte bekommt Punkte.");
            Assert.IsTrue(await WarteAsync(() => vm.ShowResultWindowCalls > 0), "Nach dem Ende geht das Bewertungsfenster nicht auf.");
        }

        /// <summary>Die Angaben sind persoenlich: am Beamer ja, in einem Grund nie - der landet in der Datenbank.</summary>
        [TestMethod]
        public async Task PersonalTextsReachTheBeamerButNeverAReason()
        {
            var vm = await OeffneMinispielAsync(MinigameKind.WhoAmongUs, f => f.DurationSeconds = 60, spielerzahl: 3);
            var (spiel, uhr) = MitUhr();
            var spieler = world!.Players;
            var regeln = (WhoAmongUsRules)spiel.Rules!;

            Assert.AreEqual(4, spiel.Setup.TotalRounds, "Eine Runde zum Schreiben und je Mitspieler eine.");
            await vm.Minispielsteuerung.StartMinispielRundeAsync();
            uhr.Vor(NachDemCountdown);

            for (var i = 0; i < 3; i++)
                await AbgebenAsync(i, new { statement = $"Geheimnis {i}" }, MinigameKind.WhoAmongUs);
            await WarteAufAsync(() => vm.Reaktion.Kopfzeile.StartsWith("3 Angaben"), vm);
            Assert.IsFalse(Beamer(vm).Contains("Geheimnis"), "Vor dem Raten steht eine Angabe am Beamer.");

            for (var runde = 0; runde < 3; runde++)
            {
                await vm.Minispielsteuerung.StartMinispielRundeAsync();
                Assert.IsFalse(Beamer(vm).Contains("Geheimnis"), "Im Countdown steht die Angabe schon am Beamer.");
                uhr.Vor(NachDemCountdown);
                var angabe = regeln.AktuelleAngabe!;
                await WarteAufAsync(() => vm.Reaktion.Kopfzeile.Contains(angabe), vm);
                var autor = int.Parse(angabe[^1..]);

                for (var i = 0; i < 3; i++)
                    await AbgebenAsync(i, new { guess = spieler[i == autor ? (i + 1) % 3 : autor].Id }, MinigameKind.WhoAmongUs);
                await WarteAufAsync(() => vm.Reaktion.Kopfzeile.Contains($"das war {spieler[autor].CalculatedDisplayName}"), vm);
            }

            Assert.AreEqual(MinigamePhase.Finished, spiel.Phase);
            Assert.AreEqual(1, regeln.TexteImSpeicher, "Die Angaben der gespielten Runden sind nicht weg.");

            foreach (var karte in vm.PlayersResultViewModel!.PlayerResultContextList)
            {
                Assert.AreEqual(ScoreSuggestion.Correction, karte.Suggestion);
                StringAssert.Contains(karte.Grund!, "Wer von uns?");
                Assert.IsFalse(karte.Grund!.Contains("Geheimnis"), "Die Angabe steht im Grund: " + karte.Grund);
            }
        }

        [TestMethod]
        public async Task HigherOrLowerHidesTheNextValueUntilEveryoneHasChosen()
        {
            var vm = await OeffneMinispielAsync(MinigameKind.HigherLower, _ => { });
            var (spiel, uhr) = MitUhr();

            // Der Pruefstand legt nur „Hinweis 1/2“ an - die Werte kommen deshalb hier dazu.
            spiel.Configure(spiel.Setup with { TotalRounds = 1, Content = [new("Eins = 1111 m", false), new("Zwei = 2222 m", false)] });
            spiel.Reset();
            var regeln = (HigherLowerRules)spiel.Rules!;

            await vm.Minispielsteuerung.StartMinispielRundeAsync();
            Assert.IsFalse(Beamer(vm).Contains("1111") || Beamer(vm).Contains("2222"), "Im Countdown steht schon ein Wert am Beamer.");
            uhr.Vor(NachDemCountdown);
            await WarteAufAsync(() => vm.Reaktion.Kopfzeile.Contains(regeln.Bisher!.Anzeige), vm);
            var hoeher = regeln.Naechster!.Zahl > regeln.Bisher!.Zahl;

            await AbgebenAsync(0, new { higher = hoeher }, MinigameKind.HigherLower);
            await WarteAufAsync(() => vm.Reaktion.Zeilen.Any(z => z.Zeit.Contains("✓")), vm);
            Assert.IsFalse(Beamer(vm).Contains(regeln.Naechster.Anzeige), "Der naechste Wert steht zu frueh am Beamer.");

            await AbgebenAsync(1, new { higher = !hoeher }, MinigameKind.HigherLower);
            await WarteAufAsync(() => vm.Reaktion.Kopfzeile.Contains(regeln.Naechster.Anzeige), vm);
            Assert.AreEqual(ScoreSuggestion.Correction, Karte(vm, world!.Players[0].Id).Suggestion);
            Assert.AreEqual(Feldpunkte(vm), Karte(vm, world.Players[0].Id).CurrentScoreManipulation);
            Assert.AreNotEqual(ScoreSuggestion.Correction, Karte(vm, world.Players[1].Id).Suggestion);
        }

        [TestMethod]
        public async Task TheColorSequenceRaceShowsLengthsAndSuggestsTheLongest()
        {
            var vm = await OeffneMinispielAsync(MinigameKind.ColorSequence, f => f.DurationSeconds = 120);
            var (spiel, uhr) = MitUhr();
            spiel.Zufall = (_, _) => 1;

            await vm.Minispielsteuerung.StartMinispielRundeAsync();
            uhr.Vor(TimeSpan.FromSeconds(20));
            await AbgebenAsync(0, new { length = 3, colors = new[] { 1, 1, 1 } }, MinigameKind.ColorSequence);
            await WarteAufAsync(() => vm.Reaktion.Zeilen.Any(z => z.Zeit.Contains('3')), vm);

            uhr.Vor(TimeSpan.FromSeconds(20));
            await AbgebenAsync(0, new { length = 4, colors = new[] { 1, 1, 1, 0 } }, MinigameKind.ColorSequence);
            await AbgebenAsync(1, new { length = 3, colors = new[] { 0, 0, 0 } }, MinigameKind.ColorSequence);
            await WarteAufAsync(() => vm.Reaktion.Kopfzeile.StartsWith("Ergebnis"), vm);

            Assert.AreEqual(Feldpunkte(vm), Karte(vm, world!.Players[0].Id).CurrentScoreManipulation);
            Assert.AreNotEqual(ScoreSuggestion.Correction, Karte(vm, world.Players[1].Id).Suggestion);
        }
    }
}
