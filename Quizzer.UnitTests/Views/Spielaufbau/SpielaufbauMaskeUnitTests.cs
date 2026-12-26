using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Questions.Teams;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Views;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;

namespace Quizzer.UnitTests.Views.Spielaufbau
{
    /// <summary>
    /// Die Maske des Spielaufbaus, geöffnet wie in der Spieleliste: erst das Fenster, dann das Spiel. Jede Bindung muss ihr
    /// Ziel finden, und in den Feldern müssen die Werte des Spiels stehen, nicht die Vorgaben von vor dem Laden.
    /// </summary>
    [TestClass]
    public class SpielaufbauMaskeUnitTests
    {
        private TestGameBuilder world = null!;

        [TestInitialize]
        public async Task SetUp()
        {
            UserPrompt.Current = new RecordingUserPrompt(answer: true);
            world = await TestGameBuilder.CreateAsync(QuestionType.Default);

            using var ctrl = new GamesController();
            var spiel = (await ctrl.GetAsync(world.Game.Id))!;

            spiel.Designation = "Maskenabend";
            spiel.Restart = true;
            (spiel.DifficultyMultiplier, spiel.DifficultyAddition) = (3, 11);
            (spiel.DifficultyMinusMultiplier, spiel.DifficultyMinusAddition) = (4, 12);
            (spiel.PhaseMultiplier, spiel.PhaseAddition, spiel.SuggestedPhases) = (5, 13, 7);
            (spiel.CellHeight, spiel.CellWidth) = (71, 131);
            (spiel.AnswerSeconds, spiel.AllowNegativeScore) = (25, false);
            (spiel.IsTeamGame, spiel.TeamCouncilSeconds, spiel.TeamMinigameScoring) = (true, 45, TeamMinigameScoring.Sum);

            await ctrl.UpdateAsync(spiel);
            await ctrl.SaveChangesAsync();
        }

        [TestCleanup]
        public async Task TearDown()
        {
            await world.DisposeAsync();
            UserPrompt.Reset();
        }

        [TestMethod]
        public async Task TheMaskShowsTheLoadedGameAndEveryBindingFindsItsTarget()
        {
            var werte = new Dictionary<string, string>();
            IReadOnlyList<string> tot = [];

            await UiTestHost.Dispatcher.InvokeAsync(async () =>
            {
                // Die Meldungen statt des Status am Element: Bindungen aus einer Vorlage gelten nicht als lokaler Wert.
                using var wache = new BindingErrorWatch();
                var fenster = new EditGameView();
                var inhalt = (FrameworkElement)fenster.Content;
                Lege(inhalt);

                await ((EditGameViewModel)fenster.DataContext).LoadModel(world.Game.Id);
                Lege(inhalt);

                // Zugeklappte Bereiche haben noch keine Felder im Baum (M75, FP8).
                foreach (var bereich in Baum.Alle<Expander>(inhalt).ToList())
                    bereich.IsExpanded = true;

                Lege(inhalt);

                foreach (var element in Baum.Alle<FrameworkElement>(inhalt))
                    Lies(element, werte);

                tot = wache.Errors.Where(e => e.Contains("path error")).ToList();

                fenster.Close();
            }).Task.Unwrap();

            Assert.AreEqual(string.Empty, string.Join("\n", tot.Distinct()), "Diese Bindungen finden ihr Ziel nicht.");

            var erwartet = new Dictionary<string, string>
            {
                ["Designation"] = "Maskenabend", ["Restart"] = "True",
                ["DifficultyMultiplier"] = "3", ["DifficultyAddition"] = "11",
                ["DifficultyMinusMultiplier"] = "4", ["DifficultyMinusAddition"] = "12",
                ["PhaseMultiplier"] = "5", ["PhaseAddition"] = "13", ["SuggestedPhases"] = "7", ["TestPhase"] = "1",
                ["Height"] = "5", ["Width"] = "5", ["CellHeight"] = "71", ["CellWidth"] = "131",
                ["AnswerSeconds"] = "25", ["AllowNegativeScore"] = "False",
                ["IsTeamGame"] = "True", ["TeamCouncilSeconds"] = "45", ["TeamMinigameSum"] = "True", ["TeamMinigameAverage"] = "False",
                ["SonderregelAnzahl"] = "2", ["SonderregelnAngekuendigt"] = "False",
            };

            var falsch = erwartet.Where(e => werte.GetValueOrDefault(e.Key) != e.Value)
                .Select(e => $"{e.Key}: erwartet {e.Value}, gezeigt {werte.GetValueOrDefault(e.Key) ?? "nichts"}");

            Assert.AreEqual(string.Empty, string.Join("; ", falsch), "Die Maske zeigt nicht das geladene Spiel.");
        }

        private static void Lege(FrameworkElement inhalt)
        {
            inhalt.Measure(new Size(1600, 1400));
            inhalt.Arrange(new Rect(0, 0, 1600, 1400));
            inhalt.UpdateLayout();
        }

        /// <summary>Der Wert unter dem letzten Glied des Pfads - wo die Eigenschaft im ViewModel liegt, ist hier gleich.</summary>
        private static void Lies(FrameworkElement element, Dictionary<string, string> werte)
        {
            var lokal = element.GetLocalValueEnumerator();

            while (lokal.MoveNext())
            {
                if (lokal.Current.Value is not BindingExpression { ParentBinding.Path.Path: { Length: > 0 } pfad })
                    continue;

                var name = pfad.Split('.')[^1];

                if (element is TextBox feld && lokal.Current.Property == TextBox.TextProperty)
                    werte[name] = feld.Text;
                else if (element is ToggleButton schalter && lokal.Current.Property == ToggleButton.IsCheckedProperty)
                    werte[name] = Convert.ToString(schalter.IsChecked, CultureInfo.InvariantCulture)!;
            }
        }
    }
}
