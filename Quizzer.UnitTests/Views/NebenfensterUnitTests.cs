using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using System.Windows;

namespace Quizzer.UnitTests.Views
{
    /// <summary>Ein Fenster neben einem anderen (M81): einmal offen, nach dem Schließen neu, und mit dem anderen zu.</summary>
    [TestClass]
    public class NebenfensterUnitTests
    {
        [TestMethod]
        public void ItIsOpenOnlyOnceAndClosesWithItsOwner() => UiTestHost.Run(() =>
        {
            var gebaut = new List<Window>();
            var besitzer = new Window { Width = 200, Height = 100, ShowInTaskbar = false };
            besitzer.Show();
            var neben = new Nebenfenster(() =>
            {
                gebaut.Add(new Window { Width = 200, Height = 100, ShowInTaskbar = false });
                return gebaut[^1];
            });

            neben.Zeige(besitzer);
            neben.Zeige(besitzer);
            Assert.AreEqual(1, gebaut.Count, "Der zweite Klick holt das offene nach vorn.");

            gebaut[0].Close();
            neben.Zeige(besitzer);
            Assert.AreEqual(2, gebaut.Count, "Ein geschlossenes Fenster lässt sich nicht noch einmal zeigen.");

            var zu = false;
            gebaut[1].Closed += (_, _) => zu = true;
            besitzer.Close();
            Assert.IsTrue(zu);
        });
    }
}
