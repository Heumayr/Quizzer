using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.ViewModels;
using Quizzer.Views;
using Quizzer.Views.GameViews;
using Quizzer.Views.QuestionTypes;
using Quizzer.UnitTests.Views.Spielaufbau;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Quizzer.UnitTests.Views
{
    /// <summary>Was die Prüfung aller Fenster gefunden hat, bleibt behoben (M75).</summary>
    [TestClass]
    public class FensterpruefungUnitTests
    {
        private TestGameBuilder world = null!;

        [TestInitialize]
        public async Task SetUp()
        {
            UserPrompt.Current = new RecordingUserPrompt(answer: true);
            world = await TestGameBuilder.CreateAsync(QuestionType.MultipleChoice, normalStepCount: 2);
        }

        [TestCleanup]
        public async Task TearDown()
        {
            await world.DisposeAsync();
            UserPrompt.Reset();
        }

        /// <summary>FP1: die Liste kennt die Ergebnisse nicht - das Fenster muss sie nachladen.</summary>
        [TestMethod]
        public async Task ThePlayerWindowGetsTheScoreHistory()
        {
            using (var ctrl = new Logic.Controller.TypedControllers.QuestionResultsController())
            {
                await ctrl.InsertAsync(new QuestionResult { PlayerId = world.Players[0].Id, GameId = world.Game.Id, QuestionBaseId = world.Question.Id, GameGridCoordinateId = world.Coordinate.Id, Score = 70 });
                await ctrl.SaveChangesAsync();
            }

            Player ausDerListe;
            using (var ctrl = new Logic.Controller.TypedControllers.PlayersController())
                ausDerListe = (await ctrl.GetAllAsync()).Single(p => p.Id == world.Players[0].Id);

            Assert.AreEqual(0, ausDerListe.CurrentQuestionResults.Count, "Die Liste lädt die Ergebnisse jetzt selbst - dann ist das Nachladen überflüssig.");
            Assert.AreEqual(1, (await PlayersViewModel.MitPunktehistorieAsync(ausDerListe)).CurrentQuestionResults.Count);
        }

        /// <summary>FP3: nach dem Editor lädt die Liste neu, und dabei gingen Sortierung und Auswahl verloren.</summary>
        [TestMethod]
        public void SortingAndSelectionSurviveAReload() => UiTestHost.Run(() =>
        {
            Player Neu(string name, Guid? id = null) => new() { Id = id ?? Guid.NewGuid(), Designation = name };

            var liste = new Verwaltungsliste<Player>(nameof(Player.Designation));
            var ansicht = liste.Ansicht;
            var (b, a) = (Neu("B"), Neu("A"));

            liste.Zeige([b, a]);
            CollectionAssert.AreEqual(new[] { "A", "B" }, ansicht.Cast<Player>().Select(p => p.Designation).ToArray(), "Ohne Grundsortierung.");

            ansicht.SortDescriptions.Clear();
            ansicht.SortDescriptions.Add(new(nameof(Player.Designation), System.ComponentModel.ListSortDirection.Descending));
            liste.Auswahl.Add(b);

            var neuesB = Neu("B2", b.Id);
            liste.Zeige([Neu("A", a.Id), neuesB, Neu("C")]);

            CollectionAssert.AreEqual(new[] { "C", "B2", "A" }, ansicht.Cast<Player>().Select(p => p.Designation).ToArray(), "Die Sortierung ging verloren.");
            Assert.AreSame(neuesB, liste.Auswahl.Single(), "Ausgewählt ist nicht die neu geladene Zeile.");

            liste.Zeige([a]);
            Assert.AreEqual(0, liste.Auswahl.Count, "Eine gelöschte Zeile ist noch ausgewählt.");
        });

        /// <summary>FP4: der Spielaufbau baute das Raster beim Öffnen zweimal.</summary>
        [TestMethod]
        public async Task OpeningTheGameEditorBuildsTheGridOnce()
        {
            var vm = new EditGameViewModel();
            await vm.LoadModel(world.Game.Id);
            var gebaut = vm.Raster.GameGridVMs;

            await vm.LoadForTestAsync();

            Assert.AreSame(gebaut, vm.Raster.GameGridVMs);
        }

        /// <summary>FP4: die Schrift einer Überschrift wird so groß wie möglich und bleibt im Feld.</summary>
        [TestMethod]
        [DataRow("Kurz", 22d, 22d)]
        [DataRow("Sehenswürdigkeiten der österreichischen Bundesländer und ihrer Hauptstädte", 7d, 16d)]
        public async Task AHeadingFillsItsFieldWithoutLeavingIt(string text, double mindestens, double hoechstens)
        {
            await UiTestHost.Dispatcher.InvokeAsync(async () =>
            {
                var feld = new TextBox { Text = text, TextWrapping = TextWrapping.Wrap, Width = 130, Height = 70, AcceptsReturn = true };
                AutoFitTextBox.SetIsEnabled(feld, true);
                var fenster = new Window { Content = feld, Width = 300, Height = 200, ShowInTaskbar = false };
                fenster.Show();
                await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);

                Assert.IsTrue(feld.FontSize >= mindestens && feld.FontSize <= hoechstens, $"Schrift {feld.FontSize:0.0}");
                Assert.IsTrue(feld.ExtentHeight <= feld.ViewportHeight + 1, $"Text {feld.ExtentHeight:0} hoch, Feld {feld.ViewportHeight:0}.");
                fenster.Close();
            }).Task.Unwrap();
        }

        /// <summary>
        /// FP5: eine Bindung an ein Objekt ohne Änderungsmeldung hält das ganze Fenster in einer statischen Tabelle fest. Rot
        /// heißt: eine neue Bindungsquelle braucht <see cref="UcViewModelBase"/>.
        /// </summary>
        [TestMethod]
        [DataRow(false, DisplayName = "Spielaufbau")]
        [DataRow(true, DisplayName = "Fragefenster")]
        public async Task AClosedWindowIsReleased(bool fragefenster)
        {
            var fenster = new List<WeakReference>();

            await UiTestHost.Dispatcher.InvokeAsync(async () =>
            {
                for (var i = 0; i < 3; i++)
                    fenster.Add(await OeffneUndSchliesseAsync(fragefenster));

                for (var i = 0; i < 5; i++)
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    await Task.Delay(50);
                    await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
                }
            }).Task.Unwrap();

            // Das zuletzt geöffnete hält WPF manchmal selbst noch (Fokus) - ein Leck hält alle.
            Assert.IsTrue(fenster.Count(f => f.IsAlive) <= 1, $"{fenster.Count(f => f.IsAlive)} von 3 geschlossenen Fenstern leben noch.");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private async Task<WeakReference> OeffneUndSchliesseAsync(bool fragefenster)
        {
            Window fenster;

            if (fragefenster)
            {
                var vm = new TestableCurrentQuestionViewModel { Coordinate = world.Coordinate };
                await vm.LoadForTestAsync();
                fenster = new QuestionMasterView { DataContext = vm };
            }
            else
            {
                fenster = new EditGameView();
                await ((EditGameViewModel)fenster.DataContext).LoadModel(world.Game.Id);
            }

            fenster.ShowInTaskbar = false;
            fenster.Show();
            await Task.Delay(300);
            fenster.Close();

            return new WeakReference(fenster);
        }

        /// <summary>FP7: gemerkt werden nur so viele Bilder, wie in die Grenze passen - das zuletzt gezeigte immer.</summary>
        [TestMethod]
        public void TheImageStoreStaysBelowItsLimit()
        {
            var geladen = new List<string>();
            BitmapSource? Lade(string pfad)
            {
                geladen.Add(pfad);
                return pfad == "kaputt" ? null : BitmapSource.Create(10, 10, 96, 96, PixelFormats.Bgra32, null, new byte[400], 40);
            }

            var vorrat = new Bildvorrat(1000, Lade);
            vorrat.Hole("a");
            vorrat.Hole("b");
            vorrat.Hole("a");
            vorrat.Hole("c");
            Assert.AreEqual((2, 800L), (vorrat.Anzahl, vorrat.Belegt));

            vorrat.Hole("A");
            CollectionAssert.AreEqual(new[] { "a", "b", "c" }, geladen, "„a“ war zuletzt gezeigt und musste bleiben.");
            vorrat.Hole("b");
            Assert.AreEqual(4, geladen.Count, "„b“ war am längsten her und musste gehen.");

            Assert.IsNull(vorrat.Hole("kaputt"));
            vorrat.Hole("kaputt");
            Assert.AreEqual(6, geladen.Count, "Ein unlesbares Bild muss beim nächsten Mal wieder versucht werden.");

            var klein = new Bildvorrat(100, Lade);
            klein.Hole("x");
            Assert.AreEqual(1, klein.Anzahl, "Auch ein zu großes Bild bleibt, solange es das letzte ist.");
        }

        /// <summary>FP8: eine leere Kachel ohne „0/0“ und „0 / −0 Punkte“.</summary>
        [TestMethod]
        public void AnEmptyCellSaysNothingItDoesNotHave()
        {
            var zelle = new GameGridCoordinateViewModel(new GameGridCoordinate { Game = new Game() });
            Assert.AreEqual((string.Empty, string.Empty), (zelle.LageImAufbau, zelle.PunkteImAufbau));

            var gemeldet = new List<string?>();
            zelle.PropertyChanged += (_, e) => gemeldet.Add(e.PropertyName);
            var frage = new DefaultQuestion { Id = Guid.NewGuid(), Points = 100 };
            zelle.QuestionsId = frage.Id;
            zelle.Question = frage;

            StringAssert.StartsWith(zelle.PunkteImAufbau, "200");
            CollectionAssert.Contains(gemeldet, nameof(zelle.PunkteImAufbau));
        }

        /// <summary>FP11: die Fußleiste des Frageneditors bleibt in der Startbreite einzeilig.</summary>
        [TestMethod]
        public void TheButtonsOfTheQuestionEditorStayOnOneLine() => UiTestHost.Run(() =>
        {
            var view = new EditQuestionsView();
            var vm = (EditQuestionViewModel)view.DataContext;
            vm.Question = new MultipleChoiceQuestion { Designation = "Wie viele?", CategoryId = Guid.NewGuid() };

            var inhalt = (FrameworkElement)view.Content;
            inhalt.Measure(new Size(view.Width - 16, 700));
            inhalt.Arrange(new Rect(0, 0, view.Width - 16, 700));
            inhalt.UpdateLayout();

            var leiste = (Panel)Baum.Alle<Button>(inhalt).Single(b => b.Command == vm.SaveAndCloseCommand).Parent;
            var zeilen = leiste.Children.OfType<Button>().Where(b => b.ActualWidth > 0).Select(b => Math.Round(b.TranslatePoint(new Point(), leiste).Y)).Distinct().ToList();

            Assert.AreEqual(1, zeilen.Count, "Die Knöpfe brechen um.");
            view.Close();
        });
    }
}
