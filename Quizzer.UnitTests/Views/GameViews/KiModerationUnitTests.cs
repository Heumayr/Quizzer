using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Views.GameViews.Spielleitung;
using System.Windows;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>„KI-Moderation" am Spielleiterfenster (M81) mit einer nachgestellten KI, ohne Datenbank.</summary>
    [TestClass]
    public class KiModerationUnitTests
    {
        private readonly List<KiHilfeAnfrage> anfragen = [];
        private readonly Game spiel = new() { Id = Guid.NewGuid(), Designation = "Quizabend" };
        private KiHilfeAntwort antwort = new() { Text = "Willkommen!" };
        private KiModerationViewModel vm = null!;

        [TestInitialize]
        public void SetUp()
        {
            var zelle = new GameGridCoordinate { Id = Guid.NewGuid(), QuestionBaseId = Guid.NewGuid(), IsDone = true };
            spiel.GameGridCoordinates.Add(zelle);

            foreach (var name in new[] { "Anna", "Bernd" })
            {
                var spieler = new Player { Id = Guid.NewGuid(), Designation = name };
                spiel.PlayerXGames.Add(new PlayerXGame { Player = spieler, PlayerId = spieler.Id });
                zelle.QuestionResults.Add(new QuestionResult { PlayerId = spieler.Id, Score = 300 });
            }

            vm = new KiModerationViewModel(() => spiel)
            {
                FrageKi = (anfrage, _) =>
                {
                    anfragen.Add(anfrage);
                    return Task.FromResult(antwort);
                },
            };
        }

        [TestMethod]
        public async Task TheTextFitsTheStandingsAndTheTone()
        {
            vm.Ton = "wie ein Sportreporter";
            await vm.SchreibeAsync(vm.Anlaesse[1]);

            StringAssert.Contains(anfragen.Single().Anweisung, "Zwischenstand");
            StringAssert.Contains(anfragen[0].Anweisung, "Sportreporter");
            StringAssert.Contains(anfragen[0].Stand, "1. Anna: 300 Punkte");
            Assert.AreEqual("Willkommen!", vm.Text);
            Assert.AreEqual("Zwischenstand", vm.Titel);
        }

        [TestMethod]
        public async Task ASecondClickKnowsWhatWasReadAlready()
        {
            await vm.SchreibeAsync(vm.Anlaesse[0]);
            Assert.IsFalse(anfragen[0].Stand.Contains("Schon vorgelesen"));

            await vm.SchreibeAsync(vm.Anlaesse[0]);
            StringAssert.Contains(anfragen[1].Stand, "Schon vorgelesen");
            StringAssert.Contains(anfragen[1].Stand, "Willkommen!");
        }

        [TestMethod]
        public async Task ATieBreakerShowsItsSolutionApartFromTheQuestion()
        {
            Assert.AreEqual(Visibility.Visible, vm.GleichstandVisibility);
            antwort = new KiHilfeAntwort
            {
                Entwurf = new() { Typ = QuestionType.Appreciate, Fragetext = "Wie viele Meter hoch ist der Dachstein?", Sollwert = 2995, Einheit = "Meter", Aufloesung = "Er ist 2995 Meter hoch." },
            };

            await vm.StelleStechfrageAsync();

            Assert.AreEqual("Wie viele Meter hoch ist der Dachstein?", vm.Text);
            StringAssert.Contains(vm.Loesung, "2995");
            Assert.AreEqual(Visibility.Visible, vm.LoesungVisibility);

            // Der nächste Text nimmt die Lösung wieder vom Bildschirm.
            antwort = new KiHilfeAntwort { Text = "Gratulation!" };
            await vm.SchreibeAsync(vm.Anlaesse[3]);
            Assert.AreEqual(Visibility.Collapsed, vm.LoesungVisibility);
        }

        [TestMethod]
        public async Task ATieBreakerWithoutANumberIsNotShown()
        {
            antwort = new KiHilfeAntwort { Entwurf = new() { Typ = QuestionType.Appreciate, Fragetext = "Wie hoch ist der Dachstein?" } };

            await vm.StelleStechfrageAsync();

            Assert.AreEqual(string.Empty, vm.Text);
            StringAssert.Contains(vm.Lauf.Status, "noch einmal");
        }
    }
}
