using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Views.BuzzerViews;
using Quizzer.Views.GameViews;
using Quizzer.Views.StaticRessources;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>
    /// Das Fragefenster ohne laufenden Buzzer-Server zeigt nichts, was nur mit Telefonen Sinn hat (M82). Ohne die
    /// Buzzer-Steuerung liefen die Bindungen ins Leere, und dann gilt bei <c>Visibility</c> der Standard „sichtbar".
    /// </summary>
    [TestClass]
    public class FragefensterOhneServerUnitTests
    {
        private static readonly string[] NurMitTelefonen = ["Runde jetzt schließen", "Runde zurücksetzen"];

        /// <summary>Haengen am Zustand der Runde - in einer frischen Frage steht keiner von beiden da, mit wie ohne Server.</summary>
        private static readonly string[] NurBeiBedarf = ["Eingaben wieder erlauben", "Team wieder freigeben"];

        private TestGameBuilder? world;

        [TestInitialize]
        public void SetUp()
        {
            UserPrompt.Current = new RecordingUserPrompt(answer: true);
            TestEnvironment.ClearSwallowedExceptions();
        }

        [TestCleanup]
        public async Task TearDown()
        {
            try
            {
                if (world != null)
                    await world.DisposeAsync();
            }
            finally
            {
                UserPrompt.Reset();
                StaticManager.Reset();
            }
        }

        [TestMethod]
        public async Task WithoutTheBuzzerServerNothingAboutPhonesIsShown()
        {
            var (knoepfe, telefone) = await SichtbaresAsync(mitServer: false);

            CollectionAssert.Contains(knoepfe, "Abschließen", "Das Fenster ist gar nicht aufgebaut.");
            foreach (var knopf in NurMitTelefonen.Concat(NurBeiBedarf))
                CollectionAssert.DoesNotContain(knoepfe, knopf);
            Assert.IsFalse(telefone, "Die Karte „Telefone“ steht leer da.");
        }

        /// <summary>Die Gegenrichtung: mit Server ist alles da, was die Runde steuert.</summary>
        [TestMethod]
        public async Task WithTheBuzzerServerTheRoundCanBeSteered()
        {
            var (knoepfe, telefone) = await SichtbaresAsync(mitServer: true);

            foreach (var knopf in NurMitTelefonen)
                CollectionAssert.Contains(knoepfe, knopf);
            foreach (var knopf in NurBeiBedarf)
                CollectionAssert.DoesNotContain(knoepfe, knopf);
            Assert.IsTrue(telefone, "Die Karte „Telefone“ fehlt.");
        }

        private async Task<(string[] Knoepfe, bool Telefone)> SichtbaresAsync(bool mitServer)
        {
            world = await TestGameBuilder.CreateAsync(QuestionType.Default, normalStepCount: 2, playerCount: 2);

            var server = StaticManager.BuzzerServerViewModel;
            server.BuzzerControlsViewModel = null;
            if (mitServer)
            {
                server.Game = world.Game;
                server.BuzzerControlsViewModel = new BuzzerControlsViewModel();
                server.BuzzerControlsViewModel.SetBuzzerVerverViewModel(server);
                server.BuzzerControlsViewModel.SetRoundInfo(world.Question);
            }

            var vm = new TestableCurrentQuestionViewModel { Coordinate = world.Coordinate };
            await vm.LoadForTestAsync();

            string[] knoepfe = [];
            var telefone = false;
            UiTestHost.Run(() =>
            {
                var inhalt = (FrameworkElement)new QuestionMasterView { DataContext = vm }.Content;
                inhalt.Measure(new Size(1300, 800));
                inhalt.Arrange(new Rect(0, 0, 1300, 800));
                inhalt.UpdateLayout();

                var sichtbar = Sichtbare(inhalt).ToList();
                knoepfe = [.. sichtbar.OfType<Button>().Select(k => k.Content?.ToString() ?? "")];
                telefone = sichtbar.OfType<BuzzerControlsView>().Any();
            });

            return (knoepfe, telefone);
        }

        /// <summary>Alles, was selbst und samt allen Vorfahren eingeblendet ist; ein zugeklappter Zweig faellt ganz weg.</summary>
        private static IEnumerable<UIElement> Sichtbare(DependencyObject wurzel)
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(wurzel); i++)
            {
                if (VisualTreeHelper.GetChild(wurzel, i) is not UIElement { Visibility: Visibility.Visible } kind)
                    continue;

                yield return kind;
                foreach (var tiefer in Sichtbare(kind))
                    yield return tiefer;
            }
        }
    }
}
