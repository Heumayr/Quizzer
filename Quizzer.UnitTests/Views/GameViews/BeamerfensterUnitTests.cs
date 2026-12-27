using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.Views.GameViews;
using System.Windows;
using System.Windows.Threading;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>Die Spieleransicht sucht sich ihren Bildschirm selbst, und die beiden Vollbild-Knöpfe kommen einander nicht in die Quere (M82).</summary>
    [TestClass]
    public class BeamerfensterUnitTests
    {
        private static readonly Int32Rect Laptop = new(0, 0, 1920, 1080);
        private static readonly Int32Rect Beamer = new(1920, 0, 1280, 800);

        private GameMasterViewModel spielleitung = null!;
        private GameMasterView spielfeld = null!;

        [TestInitialize]
        public void SetUp()
        {
            Beamerplatz.BildschirmVon = fenster => fenster is GamePlayerView && fenster.Left >= Beamer.X ? Beamer : Laptop;

            UiTestHost.Run(() =>
            {
                spielleitung = new GameMasterViewModel();
                spielfeld = new GameMasterView { DataContext = spielleitung, Left = 0, Top = 0 };
                spielfeld.Show();
            });
            Abwarten();
        }

        [TestCleanup]
        public void TearDown()
        {
            UiTestHost.Run(spielfeld.Close);
            Beamerplatz.Reset();
        }

        private static void Abwarten() => UiTestHost.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

        private GamePlayerView Oeffne(params Int32Rect[] bildschirme)
        {
            Beamerplatz.Bildschirme = () => bildschirme;
            UiTestHost.Run(() => spielleitung.Ansicht.Beamer.OeffnenCommand.Execute(null));
            Abwarten();

            return spielleitung.Ansicht.Beamer.Fenster!;
        }

        [TestMethod]
        public void TheAudienceWindowFillsTheSecondScreen()
        {
            var fenster = Oeffne(Laptop, Beamer);

            UiTestHost.Run(() =>
            {
                Assert.IsTrue(fenster.IstVollbild);
                Assert.IsGreaterThanOrEqualTo(Beamer.X, (int)fenster.RestoreBounds.Left, "Das Fenster liegt nicht auf dem zweiten Bildschirm.");
                Assert.IsFalse(spielfeld.IstVollbild, "Das Fenster der Spielleitung ging mit ins Vollbild.");
            });
        }

        /// <summary>Mit einem einzigen Bildschirm deckte Vollbild die Spielleitung zu.</summary>
        [TestMethod]
        public void WithOneScreenItStaysAWindow()
        {
            var fenster = Oeffne(Laptop);

            UiTestHost.Run(() => Assert.IsFalse(fenster.IstVollbild));
        }

        /// <summary>Der Beamer wird oft erst angesteckt, wenn das Fenster schon offen ist.</summary>
        [TestMethod]
        public void ASecondClickMovesItOnceTheProjectorIsThere()
        {
            var fenster = Oeffne(Laptop);

            Assert.AreSame(fenster, Oeffne(Laptop, Beamer), "Es ging ein zweites Fenster auf.");
            UiTestHost.Run(() => Assert.IsTrue(fenster.IstVollbild));
        }

        [TestMethod]
        public void EachFullscreenButtonSwitchesOnlyItsOwnWindow()
        {
            var fenster = Oeffne(Laptop, Beamer);
            var ansicht = spielleitung.Ansicht;

            UiTestHost.Run(() =>
            {
                Assert.AreEqual("Beamer als Fenster zeigen", ansicht.Beamer.VollbildText);
                ansicht.Beamer.VollbildCommand.Execute(null);
                Assert.IsFalse(fenster.IstVollbild);
                Assert.AreEqual("Beamer im Vollbild zeigen", ansicht.Beamer.VollbildText);

                ansicht.VollbildCommand.Execute(null);
                Assert.IsTrue(spielfeld.IstVollbild);
                Assert.IsFalse(fenster.IstVollbild, "Der Knopf der Spielleitung schaltete den Beamer mit.");
            });
        }

        [TestMethod]
        public void AfterClosingItCanBeOpenedAgain()
        {
            var erstes = Oeffne(Laptop, Beamer);
            UiTestHost.Run(erstes.Close);
            Assert.IsFalse(spielleitung.Ansicht.Beamer.IstOffen);

            Assert.AreNotSame(erstes, Oeffne(Laptop, Beamer));
        }

        [TestMethod]
        public void ClosingTheGameClosesTheAudienceWindow()
        {
            Oeffne(Laptop, Beamer);

            UiTestHost.Run(spielfeld.Close);

            Assert.IsFalse(spielleitung.Ansicht.Beamer.IstOffen);
        }

        /// <summary>Ohne Attrappe: Windows nennt mindestens einen Bildschirm, und das Spielfeld liegt auf einem davon.</summary>
        [TestMethod]
        public void TheScreensOfThisComputerAreFound()
        {
            Beamerplatz.Reset();
            var alle = Beamerplatz.Bildschirme();

            Assert.IsNotEmpty(alle);
            UiTestHost.Run(() => Assert.Contains(Beamerplatz.BildschirmVon(spielfeld), alle));
        }

        /// <summary>Wer das Fenster selbst auf den dritten Bildschirm gelegt hat, meint es so.</summary>
        [TestMethod]
        public void AWindowOnAnotherScreenIsLeftThere()
        {
            var dritter = new Int32Rect(3200, 0, 1920, 1080);

            Assert.IsNull(Beamerplatz.Waehle([Laptop, Beamer, dritter], Laptop, dritter));
            Assert.AreEqual(Beamer, Beamerplatz.Waehle([Laptop, Beamer, dritter], Laptop, Laptop));
            Assert.AreEqual(Laptop, Beamerplatz.Waehle([Laptop, Beamer], Beamer, null), "Die Spielleitung sitzt am zweiten Bildschirm.");
            Assert.IsNull(Beamerplatz.Waehle([Laptop], Laptop, Laptop));
        }
    }
}
