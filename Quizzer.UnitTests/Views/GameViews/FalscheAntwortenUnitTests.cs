using LocalBuzzer.Service.Base.States;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.TestShared;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Views.GameViews.Sub;
using System.Windows;
using static Quizzer.Views.GameViews.Sub.PlayerResultContext;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>
    /// Falsch getippt heißt nicht falsch bewertet (M82): das Programm zieht nie von selbst ab, nennt aber im Bewertungsfenster, wen
    /// es träfe, und wertet sie mit einem Klick. Dazu der Kopf des Fragefensters, wenn jeder um andere Punkte spielt.
    /// </summary>
    [TestClass]
    public class FalscheAntwortenUnitTests : SonderregelServerTestBasis
    {
        protected override int Port => TestPorts.FalscheAntworten;

        private PlayerResultContext Karte(TestableCurrentQuestionViewModel vm, int spieler)
            => vm.PlayersResultViewModel!.PlayerResultContextList.Single(k => k.Player.Id == world!.Players[spieler].Id);

        private void Waehle(TestableCurrentQuestionViewModel vm, int spieler, string taste)
            => vm.PlayersResultViewModel!.SetSelectionResult(new BuzzerKeySelector.SelectionResult
            {
                PlayerId = world!.Players[spieler].Id,
                SelectedKeys = [taste],
                CommittedResult = true,
            });

        /// <summary>Macht die erste Antwort zur richtigen und nennt ihre Taste.</summary>
        private static string Richtig(TestableCurrentQuestionViewModel vm)
        {
            var antwort = vm.Question!.Steps.First(s => !string.IsNullOrEmpty(s.QuestionViewKey));
            antwort.IsResult = true;
            return antwort.QuestionViewKey;
        }

        private const string Falsch = "falsch";

        [TestMethod]
        public async Task OneClickRatesEveryWrongAnswerButNothingIsTakenBefore()
        {
            var vm = await OeffneAsync(CellSpecialRule.None, typ: QuestionType.MultipleChoice);
            var fenster = vm.PlayersResultViewModel!;
            var minus = world!.Coordinate.CurrentMinusPoints;
            Assert.IsTrue(minus > 0, "Ohne Minuspunkte misst die Probe nichts.");
            Assert.AreEqual(Visibility.Collapsed, fenster.Falsche.Sichtbarkeit, "Vor der ersten Antwort steht schon etwas da.");

            var gemeldet = 0;
            fenster.Falsche.PropertyChanged += (_, e) => gemeldet += e.PropertyName == nameof(fenster.Falsche.Sichtbarkeit) ? 1 : 0;
            Waehle(vm, 0, Richtig(vm));
            Assert.AreEqual(Visibility.Collapsed, fenster.Falsche.Sichtbarkeit, "Eine richtige Antwort gilt als falsch.");
            Waehle(vm, 1, Falsch);
            Assert.AreEqual("Falsch werten", fenster.Falsche.Knopf);
            Waehle(vm, 2, Falsch);

            Assert.IsTrue(gemeldet > 0, "Das Fenster erfährt nichts davon.");
            Assert.AreEqual(Visibility.Visible, fenster.Falsche.Sichtbarkeit);
            Assert.AreEqual("Beide falsch werten", fenster.Falsche.Knopf);
            StringAssert.Contains(fenster.Falsche.Text, $"{world.Players[1].CalculatedDisplayName} −{minus}");
            Assert.AreEqual(0, Karte(vm, 1).CurrentScoreManipulation, "Es zieht von selbst Punkte ab.");

            fenster.Falsche.WerteCommand.Execute(null);

            CollectionAssert.AreEqual(new[] { ScoreSuggestion.Right, ScoreSuggestion.Wrong, ScoreSuggestion.Wrong },
                new[] { 0, 1, 2 }.Select(i => Karte(vm, i).Suggestion).ToList());
            Assert.AreEqual(-minus, Karte(vm, 1).CurrentScoreManipulation);
            Assert.AreEqual(Visibility.Collapsed, fenster.Falsche.Sichtbarkeit, "Nach dem Klick steht die Leiste noch da.");

            // Gebucht heisst erledigt: die Karte steht danach wieder auf „nicht bewertet", ein zweiter Klick zöge doppelt ab.
            Assert.IsTrue(await fenster.TrySaveAsync());
            Assert.AreEqual(ScoreSuggestion.None, Karte(vm, 1).Suggestion);
            Assert.AreEqual(Visibility.Collapsed, fenster.Falsche.Sichtbarkeit, "Nach dem Buchen bietet die Leiste denselben Abzug noch einmal an.");
        }

        [TestMethod]
        public async Task WithoutRatingIsADecision()
        {
            var vm = await OeffneAsync(CellSpecialRule.None, typ: QuestionType.MultipleChoice);
            Waehle(vm, 1, Falsch);
            Assert.AreEqual(Visibility.Visible, vm.PlayersResultViewModel!.Falsche.Sichtbarkeit);

            Karte(vm, 1).NoneSuggestionCommand.Execute(null);

            Assert.AreEqual(Visibility.Collapsed, vm.PlayersResultViewModel.Falsche.Sichtbarkeit, "„Ohne Wertung\" gilt nicht.");
        }

        [TestMethod]
        public async Task AtAStakeEveryoneHasTheirOwnPointsAndLosesThem()
        {
            var vm = await OeffneAsync(CellSpecialRule.Stake, spieler: 2, kontostaende: [900, 900], typ: QuestionType.MultipleChoice);
            var feld = world!.Coordinate.CurrentPoints;
            StringAssert.StartsWith(vm.Kopf.PointsNowText, $"Jetzt: richtig +{feld} · falsch");

            foreach (var (spieler, einsatz) in new[] { (0, 700), (1, 0) })
                await phones[spieler].InvokeAsync("SpielAktion", new
                {
                    kind = 0,
                    specialRule = (int)CellSpecialRule.Stake,
                    durchgang = Zustand.Durchgang,
                    payload = new { amount = einsatz },
                });
            Assert.IsTrue(await WarteAsync(() => !vm.VorphaseLaeuft), "Die Vorphase schließt nicht.");

            Assert.AreEqual("Jetzt: richtig 0 bis +700 · falsch 0 bis −700", vm.Kopf.PointsNowText);

            Waehle(vm, 0, Falsch);
            Waehle(vm, 1, Falsch);
            StringAssert.EndsWith(vm.PlayersResultViewModel!.Falsche.Text, $"bewertet: {world.Players[0].CalculatedDisplayName} −700",
                "Genannt ist nur, wen es etwas kostet.");
            vm.PlayersResultViewModel.Falsche.WerteCommand.Execute(null);
            Assert.AreEqual(-700, Karte(vm, 0).CurrentScoreManipulation);
        }
    }
}
