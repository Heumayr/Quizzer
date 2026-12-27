using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.Views;
using Quizzer.Views.GameViews;
using Quizzer.Views.Hilfe;
using System.IO;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.UnitTests.Views
{
    /// <summary>F1 schlägt das mitgelieferte Handbuch beim Abschnitt zum Fenster auf (M82).</summary>
    [TestClass]
    [DoNotParallelize]
    public class HandbuchHilfeUnitTests
    {
        private readonly List<string> geoeffnet = [];
        private readonly RecordingUserPrompt meldungen = new();
        private string pfad = string.Empty;
        private Action<string> starte = null!;

        [TestInitialize]
        public void SetUp()
        {
            (pfad, starte) = (Handbuch.Pfad, Handbuch.Starte);
            Handbuch.Starte = geoeffnet.Add;
            UserPrompt.Current = meldungen;
        }

        [TestCleanup]
        public void TearDown()
        {
            (Handbuch.Pfad, Handbuch.Starte) = (pfad, starte);
            UserPrompt.Reset();
        }

        [TestMethod]
        public void EveryWindowOpensASectionThatExists()
        {
            Assert.IsTrue(File.Exists(Handbuch.Pfad), "Das Handbuch liegt nicht neben dem Programm.");
            var handbuch = File.ReadAllText(Handbuch.Pfad);

            var fenster = typeof(WindowBase).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(WindowBase)) && !t.IsAbstract).ToList();
            Assert.IsTrue(fenster.Count > 30, "Die Suche nach den Fenstern greift nicht mehr.");

            var ohne = fenster.Where(t => !Handbuchabschnitte.JeFenster.ContainsKey(t)).Select(t => t.Name);
            Assert.AreEqual(string.Empty, string.Join(", ", ohne), "Fenster ohne Abschnitt im Handbuch");

            var tot = Handbuchabschnitte.JeFenster.Values.Distinct().Where(a => a != Handbuchabschnitte.Keiner && !handbuch.Contains($"<section id=\"{a}\">"));
            Assert.AreEqual(string.Empty, string.Join(", ", tot), "Abschnitte, die es nicht gibt");
        }

        [TestMethod]
        public void F1OpensTheManualAtTheSectionOfTheWindow()
        {
            UiTestHost.Run(() => Assert.IsTrue(DrueckeF1(new CategoriesView())));

            var seite = File.ReadAllText(geoeffnet.Single());
            Assert.Contains($"content=\"0;url={new Uri(Handbuch.Pfad).AbsoluteUri}#kategorien\"", seite);
            Assert.IsEmpty(meldungen.Informations);
        }

        /// <summary>Am Beamer säße das Handbuch vor den Gästen.</summary>
        [TestMethod]
        public void TheBeamerWindowOpensNothing()
        {
            UiTestHost.Run(() => DrueckeF1(new GamePlayerView()));

            Assert.IsEmpty(geoeffnet);
        }

        [TestMethod]
        public void TheButtonOpensTheManualFromTheStart()
        {
            Handbuch.OeffnenCommand.Execute(null);

            Assert.AreEqual(Handbuch.Pfad, geoeffnet.Single());
        }

        [TestMethod]
        public void AMissingManualIsReportedInsteadOfAnError()
        {
            Handbuch.Pfad = Path.Combine(Path.GetTempPath(), "gibt-es-nicht.html");

            Handbuch.Oeffne("joker");

            Assert.IsEmpty(geoeffnet);
            Assert.Contains("gibt-es-nicht.html", meldungen.Informations.Single());
        }

        private static bool DrueckeF1(Window fenster)
        {
            fenster.WindowStartupLocation = WindowStartupLocation.Manual;
            (fenster.Left, fenster.Top) = (-3000, -3000);
            fenster.Show();

            try
            {
                var taste = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(fenster), 0, Key.F1)
                {
                    RoutedEvent = Keyboard.PreviewKeyDownEvent,
                };
                fenster.RaiseEvent(taste);

                return taste.Handled;
            }
            finally
            {
                fenster.Close();
            }
        }
    }
}
