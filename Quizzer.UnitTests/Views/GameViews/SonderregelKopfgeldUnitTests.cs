using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Questions.Minispiele;
using Quizzer.DataModels.Questions.Sonderregeln;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Logic.Spielablauf;
using Quizzer.TestShared;
using System.Windows;
using static Quizzer.Views.GameViews.Sub.PlayerResultContext;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>
    /// Kopfgeld im Fragefenster (M35 C3b), echter Server: keine Vorphase, die Frage geht gleich auf die Telefone, der
    /// Beamer nennt den Gesuchten mit Symbol. Je richtigem Jaeger zahlt der Gesuchte, der nicht richtig ist - auch ohne
    /// eigene Bewertung -, und die Ruecknahme dreht alle Karten zurueck.
    /// </summary>
    [TestClass]
    public class SonderregelKopfgeldUnitTests : SonderregelServerTestBasis
    {
        protected override int Port => TestPorts.SonderregelKopfgeld;

        [TestMethod]
        public async Task EveryRightHunterTakesTheBountyFromTheLeaderWhoIsNotRight()
        {
            ZelleEinrichten = z => z.SpecialRuleShare = 50;
            var vm = await OeffneAsync(CellSpecialRule.Bounty, spieler: 3, kontostaende: [70, 20, 20]);
            var feld = world!.Coordinate.CurrentPoints;
            var kopfgeld = Punkteanteil.Von(feld, 50);
            var (anna, bert, clara) = (Karte(vm, 0), Karte(vm, 1), Karte(vm, 2));

            Assert.IsFalse(vm.VorphaseLaeuft, "Das Kopfgeld spielt eine Vorphase.");
            Assert.AreEqual(vm.Question!.BuzzerControlsLayout, vm.CurrentBuzzerLayout, "Die Frage ging nicht gleich auf die Telefone.");
            Assert.AreEqual(Visibility.Visible, vm.Sonderregel.HinweisVisibility, "Der Beamer nennt den Gesuchten nicht.");
            Assert.AreEqual($"{SpecialRuleProfiles.Symbol} Kopfgeld auf {world.Players[0].CalculatedDisplayName}", vm.Sonderregel.Hinweis);
            Assert.AreEqual("Gesucht", anna.SonderregelText);

            // --- Ohne Vorphase erklaert sich die Regel auf dem Startbildschirm, danach gehoert er der Frage (M82) ---
            Assert.IsTrue(vm.CurrentStep?.IsStart, "Die Frage beginnt nicht am Start - dann misst das Folgende nichts.");
            Assert.IsTrue(vm.Sonderregel.AmStart, "Das Kopfgeld erklaert sich nirgends.");
            Assert.AreEqual("Sonderregel: Kopfgeld", vm.Vorlesen.Kopf);
            StringAssert.StartsWith(vm.Vorlesen.Text, vm.Sonderregel.Regeltext);
            StringAssert.EndsWith(vm.Vorlesen.Text, vm.Question.QuestionText);
            Assert.AreEqual("Die Mitspieler sehen die Regel.", vm.Vorlesen.MitspielerSehen);
            Assert.AreEqual(string.Empty, vm.Sonderregel.Stand);
            await vm.NextStepCommnad!.ExecuteAsync(null);
            Assert.AreNotEqual("Sonderregel: Kopfgeld", vm.Vorlesen.Kopf, "Nach dem Start steht noch die Regel da.");
            Assert.AreEqual("Jäger", bert.SonderregelText);

            // --- Bert richtig: Anna zahlt, ohne bewertet zu sein ---
            bert.Suggestion = ScoreSuggestion.Right;
            Assert.AreEqual(feld + kopfgeld, bert.CurrentScoreManipulation, "Der Jaeger bekommt das Kopfgeld nicht.");
            Assert.AreEqual(-kopfgeld, anna.CurrentScoreManipulation, "Die unbewertete Gesuchte zahlt nicht.");
            Assert.AreEqual(ScoreSuggestion.Correction, anna.Suggestion);

            // --- Clara auch: Anna zahlt zweimal ---
            clara.Suggestion = ScoreSuggestion.Right;
            Assert.AreEqual(-2 * kopfgeld, anna.CurrentScoreManipulation, "Die Gesuchte zahlt nicht je Jaeger.");

            // --- Anna doch richtig: niemand bekommt etwas von ihr ---
            anna.Suggestion = ScoreSuggestion.Right;
            Assert.AreEqual(feld, bert.CurrentScoreManipulation, "Bert behaelt das Kopfgeld, obwohl Anna richtig ist.");
            Assert.AreEqual(feld, anna.CurrentScoreManipulation);

            // --- Ruecknahme: Anna unbewertet, beide Jaeger richtig - gebucht, dann vollstaendig zurueck ---
            anna.Suggestion = ScoreSuggestion.None;
            var merk = LetzteWertung.Merke(world.Game, world.Coordinate);
            foreach (var karte in new[] { anna, bert, clara })
                karte.SetManipulationToResult();
            world.Coordinate.QuestionResults = vm.PlayersResultViewModel!.Results;

            CollectionAssert.AreEquivalent(
                new[] { (anna.Player.Id, -2 * kopfgeld), (bert.Player.Id, feld + kopfgeld), (clara.Player.Id, feld + kopfgeld) },
                merk.Aenderungen().ToList(), "Die Ruecknahme sieht das Kopfgeld nicht auf allen Karten.");
            await merk.NimmZurueckAsync(world.Game);
            Assert.IsTrue(world.Coordinate.QuestionResults.All(r => r.FinalScore == 0), "Nach der Ruecknahme steht noch ein Teil des Kopfgelds.");
        }

        /// <summary>Sind alle gleichauf, ist niemand gesucht - dann wird auch keine Regel vorgelesen.</summary>
        [TestMethod]
        public async Task WithoutALeaderNothingIsExplained()
        {
            var vm = await OeffneAsync(CellSpecialRule.Bounty, spieler: 2, kontostaende: [20, 20]);

            Assert.IsFalse(vm.Sonderregel.AmStart, "Es wird ein Kopfgeld erklaert, das nicht gilt.");
            Assert.AreEqual(vm.Question!.TypDisplayName, vm.Vorlesen.Kopf);
        }

        /// <summary>R4-5: „Ohne Wertung“ von Hand auf der Karte der Gesuchten - sie zahlt weiter, sonst bekaeme der Jaeger Punkte aus dem Nichts.</summary>
        [TestMethod]
        public async Task TheLeaderStillPaysAfterNoRatingByHand()
        {
            ZelleEinrichten = z => z.SpecialRuleShare = 50;
            var vm = await OeffneAsync(CellSpecialRule.Bounty, spieler: 3, kontostaende: [70, 20, 20]);
            var kopfgeld = Punkteanteil.Von(world!.Coordinate.CurrentPoints, 50);
            var (anna, bert) = (Karte(vm, 0), Karte(vm, 1));

            anna.NoneSuggestionCommand.Execute(null);
            bert.Suggestion = ScoreSuggestion.Right;

            Assert.AreEqual(-kopfgeld, anna.CurrentScoreManipulation, "Nach „Ohne Wertung“ von Hand zahlt die Gesuchte das Kopfgeld nicht.");
        }

        /// <summary>M35 C9: ein gespeichertes Kopfgeld ist ein Klau des Jaegers - je Gesuchtem, bei dem er kassiert.</summary>
        [TestMethod]
        public async Task ASavedBountyIsAStealOfTheHunter()
        {
            ZelleEinrichten = z => z.SpecialRuleShare = 50;
            var vm = await OeffneAsync(CellSpecialRule.Bounty, spieler: 3, kontostaende: [70, 20, 20]);
            var (anna, bert, clara) = (Karte(vm, 0), Karte(vm, 1), Karte(vm, 2));

            bert.Suggestion = ScoreSuggestion.Right;
            clara.Suggestion = ScoreSuggestion.Wrong;
            StringAssert.Contains(bert.SuggestionText, "Kopfgeld von", "Ohne Kopfgeld auf der Karte misst der Test nichts.");

            Assert.IsTrue(await vm.PlayersResultViewModel!.TrySaveAsync(), "Das Speichern scheiterte.");

            using var ctrl = new QuestionResultsController();
            var zeilen = await ctrl.GetAllResultsForCoordinate(world!.Coordinate.Id) ?? new();
            CollectionAssert.AreEqual(new[] { 0, 1, 0 },
                new[] { anna, bert, clara }.Select(k => zeilen.Single(r => r.PlayerId == k.Player.Id).Steals).ToList(),
                "Nur der Jaeger, der kassiert, hat einen Klau.");
        }

        [TestMethod]
        public async Task WhenAllAreTiedThereIsNoBounty()
        {
            var vm = await OeffneAsync(CellSpecialRule.Bounty, spieler: 2, kontostaende: [30, 30]);
            var feld = world!.Coordinate.CurrentPoints;

            StringAssert.Contains(vm.Sonderregel.Hinweis, "Kein Kopfgeld", "Der Beamer sagt nicht, dass das Kopfgeld entfaellt.");

            Karte(vm, 1).Suggestion = ScoreSuggestion.Right;
            Assert.AreEqual(feld, Karte(vm, 1).CurrentScoreManipulation, "Ohne Gesuchten gibt es trotzdem Kopfgeld.");
            Assert.AreEqual(0, Karte(vm, 0).CurrentScoreManipulation, "Ohne Gesuchten zahlt trotzdem jemand.");
        }
    }
}
