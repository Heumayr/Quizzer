using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Views;
using Quizzer.Views.QuestionTypes;
using System.Windows;
using System.Windows.Controls;

namespace Quizzer.UnitTests.Views.Spielaufbau
{
    /// <summary>
    /// Nichts Getipptes geht still verloren (M51, Nummer 1): Spielaufbau und Frageneditor fragen vor dem Schließen - und nur,
    /// wenn es etwas zu verlieren gibt.
    /// </summary>
    [TestClass]
    public class UngespeichertUnitTests
    {
        private RecordingUserPrompt prompt = null!;
        private TestGameBuilder world = null!;

        [TestInitialize]
        public async Task SetUp()
        {
            Antworte(true);
            world = await TestGameBuilder.CreateAsync(QuestionType.Default);
        }

        [TestCleanup]
        public async Task TearDown()
        {
            UserPrompt.Current = new RecordingUserPrompt(answer: true);
            await world.DisposeAsync();
            UserPrompt.Reset();
        }

        private void Antworte(bool ja) => UserPrompt.Current = prompt = new RecordingUserPrompt(ja);

        private async Task<EditGameViewModel> SpielaufbauAsync()
        {
            var vm = new EditGameViewModel();
            await vm.LoadModel(world.Game.Id);
            await vm.LoadForTestAsync();
            return vm;
        }

        [TestMethod]
        public async Task AFreshlyOpenedGameHasNothingToLose()
            => Assert.IsFalse((await SpielaufbauAsync()).HasUnsavedChanges, "Schon das Oeffnen gilt als Aenderung - dann fragt jedes Schliessen.");

        [TestMethod]
        public async Task SettingsAndHeadersCountUntilTheyAreSaved()
        {
            var vm = await SpielaufbauAsync();

            vm.Punkte.PhaseAddition += 5;
            Assert.IsTrue(vm.HasUnsavedChanges, "Eine Einstellung zaehlt nicht.");
            await vm.VMSaveAsync();
            Assert.IsFalse(vm.HasUnsavedChanges, "Nach dem Speichern gilt der Aufbau noch als geaendert.");

            vm.Raster.GameGridVMs.ColumnHeaderVMs[0].Text = "Berge";
            Assert.IsTrue(vm.HasUnsavedChanges, "Eine Ueberschrift zaehlt nicht.");
            vm.Raster.GameGridVMs.ColumnHeaderVMs[0].Text = "1";
            Assert.IsFalse(vm.HasUnsavedChanges, "Zurueckgetippt ist nichts mehr zu verlieren.");
        }

        [TestMethod]
        public async Task ARefusedSaveKeepsTheChangesUnsaved()
        {
            var vm = await SpielaufbauAsync();
            (vm.Punkte.PhaseMultiplier, vm.Punkte.PhaseAddition) = (0, 0);

            await ((AsyncRelayCommand)vm.SaveAndCloseCommand).ExecuteAsync(null);

            Assert.AreEqual(1, prompt.Informs.Count);
            Assert.IsTrue(vm.HasUnsavedChanges);
        }

        /// <summary>Ein echtes Fenster: Nein hält es offen, Ja schließt es.</summary>
        [TestMethod]
        public async Task ClosingTheWindowAsksAndNoKeepsItOpen()
        {
            var vm = await SpielaufbauAsync();
            vm.Designation = "Umbenannt";
            var (nachNein, nachJa) = (true, true);

            Antworte(false);
            UiTestHost.Run(() =>
            {
                var fenster = new EditGameView { DataContext = vm };
                var geschlossen = false;
                fenster.Closed += (_, _) => geschlossen = true;

                fenster.Close();
                nachNein = geschlossen;
            });

            StringAssert.Contains(prompt.Confirms.Single().Message, "Umbenannt");
            Assert.IsFalse(nachNein, "Trotz Nein ist das Fenster zu.");

            Antworte(true);
            UiTestHost.Run(() =>
            {
                var fenster = new EditGameView { DataContext = vm };
                var geschlossen = false;
                fenster.Closed += (_, _) => geschlossen = true;

                fenster.Close();
                nachJa = geschlossen;
            });

            Assert.IsTrue(nachJa, "Trotz Ja bleibt das Fenster offen.");
        }

        /// <summary>LostFocus-Felder haben beim Escape noch nichts übergeben - das Getippte muss trotzdem zählen.</summary>
        [TestMethod]
        public async Task TextStillInTheFocusedFieldCounts()
        {
            var vm = await SpielaufbauAsync();

            Antworte(false);
            UiTestHost.Run(() =>
            {
                var fenster = new EditGameView { DataContext = vm };
                var inhalt = (FrameworkElement)fenster.Content;
                inhalt.Measure(new Size(1200, 800));
                inhalt.Arrange(new Rect(0, 0, 1200, 800));
                inhalt.UpdateLayout();

                var feld = Baum.Alle<TextBox>(inhalt).First(t => t.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path == nameof(vm.Designation));
                System.Windows.Input.FocusManager.SetFocusedElement(fenster, feld);
                feld.Text = "Noch nicht uebergeben";

                Assert.IsFalse(vm.HasUnsavedChanges, "Das Feld uebergibt sofort - dann misst dieser Test nichts.");
                fenster.Close();
            });

            Assert.AreEqual(1, prompt.Confirms.Count, "Das zuletzt Getippte ging ohne Frage verloren.");
        }

        // ---- Verkleinern ----

        [TestMethod]
        public async Task ShrinkingAsksBeforeAQuestionFallsOffTheField()
        {
            await VerschiebeFrageNachAsync(4);
            var vm = await SpielaufbauAsync();

            Antworte(false);
            vm.Raster.Width = 3;
            await Task.Delay(1500);

            Assert.AreEqual(1, prompt.Confirms.Count, "Es wurde nicht gefragt.");
            Assert.AreEqual(5, vm.Raster.Width, "Nach dem Nein steht noch die kleinere Zahl da.");
            Assert.AreEqual(1, await BelegteZellenAsync());

            Antworte(true);
            vm.Raster.Width = 3;
            await Task.Delay(1500);
            Assert.AreEqual(0, await BelegteZellenAsync(), "Nach dem Ja liegt die Frage noch auf dem Feld.");
        }

        [TestMethod]
        public async Task ShrinkingAwayEmptyCellsDoesNotAsk()
        {
            var vm = await SpielaufbauAsync();
            vm.Raster.Width = 3;
            await Task.Delay(1500);

            Assert.AreEqual(0, prompt.Confirms.Count);
            Assert.AreEqual(15, vm.Raster.GameGridVMs.CellVMs.Count);
        }

        private async Task VerschiebeFrageNachAsync(int x)
        {
            using var ctrl = new GameGridCoordinatesController();
            var zelle = (await ctrl.GetAllAsync()).Single(z => z.Id == world.Coordinate.Id);
            zelle.X = x;
            await ctrl.UpsertAsync(zelle);
            await ctrl.SaveChangesAsync();
        }

        private async Task<int> BelegteZellenAsync()
        {
            using var ctrl = new GameGridCoordinatesController();
            return (await ctrl.GetAllAsync()).Count(z => z.GameId == world.Game.Id && z.HatFrage);
        }

        // ---- Frageneditor ----

        private static async Task<EditQuestionViewModel> EditorAsync(QuestionBase frage)
        {
            var vm = new EditQuestionViewModel();
            await vm.SetModel(frage);
            await vm.LoadForTestAsync();
            return vm;
        }

        /// <summary>Über alle Typen: eine neue und eine gespeicherte Frage gelten nach dem Öffnen als unverändert.</summary>
        [TestMethod]
        public async Task AFreshlyOpenedQuestionHasNothingToLose()
        {
            Assert.IsFalse((await EditorAsync(world.Question)).HasUnsavedChanges);

            foreach (var typ in Enum.GetValues<QuestionType>().Where(t => DataModels.Questions.QuestionTypeProfiles.All.Any(p => p.Typ == t)))
                Assert.IsFalse((await EditorAsync(Quizzer.DataModels.Helpers.Factory.CreateNewQuestion(typ))).HasUnsavedChanges, typ.ToString());
        }

        [TestMethod]
        public async Task TextAndRowsOfAQuestionCountUntilTheyAreSaved()
        {
            var vm = await EditorAsync(world.Question);

            vm.Fragetext += " Genau?";
            Assert.IsTrue(vm.HasUnsavedChanges, "Der Fragetext zaehlt nicht.");
            await ((AsyncRelayCommand)vm.SaveCommand).ExecuteAsync(null);
            Assert.IsFalse(vm.HasUnsavedChanges, "Nach dem Speichern gilt die Frage noch als geaendert.");

            vm.Zeileneditor!.Zeilen[0].Text = "Ein anderer Hinweis";
            Assert.IsTrue(vm.HasUnsavedChanges, "Eine Zeile der Typmaske zaehlt nicht - sie geht erst beim Speichern in die Frage.");
        }

        [TestMethod]
        public async Task ChoosingTheTypeOfAnEmptyQuestionIsNoChange()
        {
            var vm = await EditorAsync(new DefaultQuestion());

            vm.GewaehlterTyp = vm.TypProfile.First(p => p.Typ == QuestionType.MultipleChoice);
            Assert.IsFalse(vm.HasUnsavedChanges);

            vm.Fragetext = "Wer war es?";
            vm.GewaehlterTyp = vm.TypProfile.First(p => p.Typ == QuestionType.Ordering);
            Assert.IsTrue(vm.HasUnsavedChanges, "Der Typwechsel hat den getippten Fragetext als gespeichert verbucht.");
        }

        [TestMethod]
        public async Task ARefusedSaveDoesNotThrowTheInputAway()
        {
            var vm = await EditorAsync(world.Question);
            vm.Bezeichnung = string.Empty;
            vm.Fragetext = "Neu getippt";
            vm.Bezeichnung = string.Empty;

            await ((AsyncRelayCommand)vm.SaveAndCloseCommand).ExecuteAsync(null);

            Assert.AreEqual("Neu getippt", vm.Fragetext, "Das abgewiesene Speichern hat neu geladen.");
            Assert.IsTrue(vm.HasUnsavedChanges);
        }

        [TestMethod]
        public async Task CancellingTheEditorAsks()
        {
            var vm = await EditorAsync(world.Question);
            vm.Fragetext = "Neu getippt";

            Antworte(false);
            var geschlossen = false;
            UiTestHost.Run(() =>
            {
                var fenster = new EditQuestionsView { DataContext = vm };
                vm.Window = fenster;
                fenster.Closed += (_, _) => geschlossen = true;
                vm.CancelCommand.Execute(null);
            });

            Assert.AreEqual(1, prompt.Confirms.Count);
            Assert.IsFalse(geschlossen);
        }
    }
}
