using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Views.GameViews;
using Quizzer.Views.GameViews.Spielleitung;
using System.Windows;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>Die Pause am Beamer (M82).</summary>
    [TestClass]
    public class PausenbildUnitTests
    {
        private static Pausenbild Um(int stunde, int minute) => new() { Jetzt = () => new DateTime(2026, 12, 27, stunde, minute, 20) };

        [TestMethod]
        public void TheTimeIsRoundedUpToFiveMinutes()
        {
            var pause = Um(20, 31);

            pause.PauseCommand.Execute("10");

            Assert.AreEqual("Weiter um 20:45 Uhr", pause.Zeile);
            Assert.AreEqual(Visibility.Visible, pause.Sichtbarkeit);
        }

        [TestMethod]
        public void ThePlainButtonStartsAndEndsIt()
        {
            var pause = Um(20, 31);

            pause.PauseCommand.Execute(null);
            Assert.AreEqual("Gleich geht es weiter", pause.Zeile);
            Assert.AreEqual("Pause beenden", pause.KnopfText);

            pause.PauseCommand.Execute(null);
            Assert.AreEqual(Visibility.Collapsed, pause.Sichtbarkeit);
            Assert.AreEqual("Pause", pause.KnopfText);
        }

        /// <summary>Verlängern: die Minuten gelten ab jetzt, die Pause geht dabei nicht kurz weg.</summary>
        [TestMethod]
        public void MinutesDuringABreakExtendIt()
        {
            var pause = Um(20, 31);
            pause.PauseCommand.Execute("10");

            pause.PauseCommand.Execute("20");

            Assert.IsTrue(pause.Laeuft);
            Assert.AreEqual("Weiter um 20:55 Uhr", pause.Zeile);
        }

        /// <summary>Vergisst die Spielleitung die Pause, soll die Frage nicht unter ihr liegen.</summary>
        [TestMethod]
        public void TheNextQuestionEndsTheBreak()
        {
            UiTestHost.Run(() =>
            {
                var beamer = new GamePlayerViewModel();
                beamer.Pause.PauseCommand.Execute(null);

                beamer.SetView(null);
                Assert.IsTrue(beamer.Pause.Laeuft, "Das Raster allein beendet keine Pause.");

                beamer.SetView(new object());
                Assert.IsFalse(beamer.Pause.Laeuft);
            });
        }
    }
}
