using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Questions;
using Quizzer.Views.GameViews.QuestionViews.Typed.Media;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>
    /// Nur der festgelegte Teil läuft (M52). Geprüft am nachgestellten Laufwerk - ob Windows an der Stelle wirklich
    /// anfängt, zeigt erst das Gerät.
    /// </summary>
    [TestClass]
    public class AusschnittspielerUnitTests
    {
        /// <summary>Schreibt mit, was geschieht. Wie das <c>MediaElement</c> vergisst es eine Stelle, die vor dem Öffnen gesetzt wird.</summary>
        private sealed class Laufwerk : IMedienlaufwerk
        {
            private TimeSpan stelle;

            public List<string> Verlauf { get; } = [];
            public bool Offen { get; set; }

            public TimeSpan Position
            {
                get => stelle;
                set
                {
                    if (!Offen)
                        return;

                    stelle = value;
                    Verlauf.Add("bei " + value.TotalSeconds);
                }
            }

            public TimeSpan? Dauer { get; set; }
            public bool IsMuted { get; set; }

            public void Play() => Verlauf.Add(IsMuted ? "spielt stumm" : "spielt");
            public void Pause() => Verlauf.Add("Pause");
            public void Stop() { stelle = TimeSpan.Zero; Verlauf.Add("Stop"); }

            public void SpieltBis(double sekunden) => stelle = TimeSpan.FromSeconds(sekunden);
        }

        private readonly Laufwerk laufwerk = new() { Dauer = TimeSpan.FromSeconds(200) };
        private int enden;

        private Ausschnittspieler Spieler(int startMs, int endMs)
        {
            var spieler = new Ausschnittspieler(laufwerk, () => enden++);
            spieler.Lade(new Medienausschnitt(startMs, endMs));
            return spieler;
        }

        private void Oeffne(Ausschnittspieler spieler)
        {
            laufwerk.Offen = true;
            spieler.Geoeffnet();
        }

        [TestMethod]
        public void NothingIsHeardBeforeTheStartIsReached()
        {
            var spieler = Spieler(30_000, 40_000);

            spieler.Starte();
            CollectionAssert.AreEqual(new[] { "spielt stumm" }, laufwerk.Verlauf, "Vor dem Öffnen ist der Anfang der Datei zu hören.");

            Oeffne(spieler);
            Assert.AreEqual(30, laufwerk.Position.TotalSeconds);
            Assert.IsFalse(laufwerk.IsMuted, "Nach dem Sprung bleibt der Ton aus.");
        }

        [TestMethod]
        public void ItStopsAtTheEndOnceAndStartsAgainAtTheStart()
        {
            var spieler = Spieler(30_000, 40_000);
            spieler.Starte();
            Oeffne(spieler);

            laufwerk.SpieltBis(39.9);
            spieler.Pruefe();
            Assert.IsTrue(spieler.Laeuft, "Es hört vor dem Ende auf.");

            laufwerk.SpieltBis(40);
            spieler.Pruefe();
            spieler.Pruefe();
            Assert.AreEqual((1, "Pause", false), (enden, laufwerk.Verlauf[^1], spieler.Laeuft));

            spieler.Halte();
            spieler.Starte();
            Assert.AreEqual(30, laufwerk.Position.TotalSeconds, "Das zweite Abspielen beginnt nicht am Anfang des Ausschnitts.");
            Assert.AreEqual("spielt", laufwerk.Verlauf[^1]);
        }

        [TestMethod]
        public void TheMutedBeamerStaysMuted()
        {
            var spieler = Spieler(30_000, 0);
            spieler.Starte(stumm: true);
            Oeffne(spieler);

            Assert.IsTrue(laufwerk.IsMuted, "Der Beamer spielt den Ton mit - ein Echo.");
        }

        /// <summary>Ohne Ausschnitt bleibt alles beim Alten: hörbar vom ersten Takt, kein Sprung, kein Ende.</summary>
        [TestMethod]
        public void WithoutASelectionTheWholeFilePlays()
        {
            var spieler = Spieler(0, 0);
            spieler.Starte();
            Oeffne(spieler);
            laufwerk.SpieltBis(199);
            spieler.Pruefe();

            CollectionAssert.AreEqual(new[] { "spielt" }, laufwerk.Verlauf);
            Assert.AreEqual(0, enden);
        }

        [TestMethod]
        public void AStartBehindTheFilePlaysFromTheBeginning()
        {
            var spieler = Spieler(300_000, 0);
            spieler.Starte();
            Oeffne(spieler);

            CollectionAssert.AreEqual(new[] { "spielt stumm" }, laufwerk.Verlauf);
            Assert.IsFalse(laufwerk.IsMuted);
        }
    }
}
