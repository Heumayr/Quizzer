using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Views;
using Quizzer.Views.Spielaufbau;

namespace Quizzer.UnitTests.Views.Spielaufbau
{
    /// <summary>„Lücken mit KI füllen" (M51, Nummer 11) mit einer nachgestellten KI: Aufrufe, Auswahl, Übernahme.</summary>
    [TestClass]
    public class KiLueckenUnitTests
    {
        private readonly List<KiEntwurfAnfrage> anfragen = [];
        private TestGameBuilder world = null!;
        private EditGameViewModel aufbau = null!;
        private KiLueckenViewModel vm = null!;

        [TestInitialize]
        public async Task SetUp()
        {
            UserPrompt.Current = new RecordingUserPrompt(answer: true);
            world = await TestGameBuilder.CreateAsync(QuestionType.Default);
            aufbau = new EditGameViewModel();
            await aufbau.LoadModel(world.Game.Id);
            aufbau.Raster.GameGridVMs.ColumnHeaderVMs[0].Text = world.Category.Designation;

            vm = new KiLueckenViewModel(aufbau)
            {
                FrageStatus = _ => Task.FromResult(new KiStatusDto(true, string.Empty, 20, false, "Probe-KI")),
                FrageKi = (anfrage, _) => Antworte(anfrage),
            };
            await vm.LoadAsync();
        }

        [TestCleanup]
        public async Task TearDown()
        {
            await world.DisposeAsync();
            UserPrompt.Reset();
        }

        private static readonly string[] Themen = ["Ortler", "Zugspitze", "Dachstein", "Wildspitze", "Triglav", "Säntis"];

        private Task<KiEntwurfAntwort> Antworte(KiEntwurfAnfrage anfrage)
        {
            anfragen.Add(anfrage);
            var ab = (anfragen.Count - 1) * 2;

            return Task.FromResult(new KiEntwurfAntwort
            {
                VerbleibendHeute = 20 - anfragen.Count,
                Entwuerfe = Enumerable.Range(0, anfrage.Anzahl).Select(i => Entwurf($"{Themen[(ab + i) % Themen.Length]} {ab}{i}", (5 - i) * 100)).ToList(),
            });
        }

        private static KiFrageEntwurf Entwurf(string name, int punkte) => new()
        {
            Typ = QuestionType.Default, Fragetext = $"{name}?", Punkte = punkte, Aufloesung = $"Lösung {name}",
            Zeilen = [new KiZeile { Text = $"Hinweis {name}" }],
        };

        [TestMethod]
        public async Task DraftsFillTheGapsFromEasyToHardAndAreStoredOnlyWhenAccepted()
        {
            StringAssert.Contains(vm.Aufwand, "einen Aufruf");
            StringAssert.Contains(vm.Aufwand, "20 frei");

            await vm.DraftAsync();

            Assert.AreEqual(4, anfragen.Single().Anzahl, "Die Spalte hat vier leere Zellen.");
            CollectionAssert.AreEqual(new[] { (1, 200), (2, 300), (3, 400), (4, 500) },
                vm.Entwuerfe.Select(e => (e.Belegung.Zelle.Y, e.Belegung.Frage.Points)).ToList());
            Assert.IsTrue(vm.HasUnsavedChanges);
            Assert.AreEqual(1, aufbau.Zellen.Count(z => z.HatFrage), "Ein Entwurf liegt schon vor dem Uebernehmen auf dem Feld.");

            vm.Entwuerfe[0].Gewaehlt = false;
            await vm.AcceptAsync();

            Assert.IsFalse(vm.HasUnsavedChanges);
            Assert.AreEqual(4, aufbau.Zellen.Count(z => z.HatFrage));
            Assert.IsFalse(aufbau.Zellen.Single(z => z.X == 0 && z.Y == 1).HatFrage, "Der abgewaehlte Entwurf wurde uebernommen.");
            Assert.AreEqual(3, aufbau.Pruefliste.Befunde.Count(b => b.Text.Contains("noch nicht geprüft")));
        }

        [TestMethod]
        public async Task AskingAgainReplacesOnlyWhatWasUnticked()
        {
            await vm.DraftAsync();
            var behalten = vm.Entwuerfe.Skip(1).ToList();
            var verworfen = vm.Entwuerfe[0];
            verworfen.Gewaehlt = false;

            await vm.DraftAsync();

            Assert.AreEqual(1, anfragen[1].Anzahl);
            StringAssert.Contains(anfragen[1].Wuensche!, verworfen.Belegung.Frage.Designation);
            CollectionAssert.IsSubsetOf(behalten, vm.Entwuerfe);
            CollectionAssert.DoesNotContain(vm.Entwuerfe, verworfen);
            Assert.AreEqual(4, vm.Entwuerfe.Count);
        }

        [TestMethod]
        public async Task ADraftThatRepeatsAnExistingQuestionIsLeftOut()
        {
            vm.FrageKi = (_, _) => Task.FromResult(new KiEntwurfAntwort
            {
                Entwuerfe = [new KiFrageEntwurf { Typ = QuestionType.Default, Fragetext = world.Question.QuestionText, Punkte = 100, Aufloesung = "3798" }, Entwurf("Ortler", 200)],
            });

            await vm.DraftAsync();

            Assert.AreEqual("Ortler?", vm.Entwuerfe.Single().Fragetext);
            Assert.IsTrue(vm.Hinweise.Any(h => h.Contains("weggelassen")), string.Join(" | ", vm.Hinweise));
        }

        /// <summary>Zwei Spalten, die zweite Anfrage scheitert: die Entwürfe der ersten haben schon einen Aufruf gekostet.</summary>
        [TestMethod]
        public async Task WhatArrivedBeforeAFailureStays()
        {
            aufbau.Raster.GameGridVMs.ColumnHeaderVMs[1].Text = "Vulkane";
            await vm.LoadAsync();
            vm.FrageKi = (a, _) => anfragen.Count == 0 ? Antworte(a) : throw new OperationCanceledException();

            await vm.DraftAsync();

            Assert.AreEqual(4, vm.Entwuerfe.Count);
            Assert.IsFalse(vm.Arbeitet);
            StringAssert.StartsWith(vm.Status, "Abgebrochen");
        }
    }
}
