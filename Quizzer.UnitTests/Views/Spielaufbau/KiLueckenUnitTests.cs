using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Logic.Bilder;
using Quizzer.Logic.Ki;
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

            vm = new KiLueckenViewModel(aufbau);
            vm.Bau.FrageStatus = _ => Task.FromResult(new KiStatusDto(true, string.Empty, 20, false, "Probe-KI"));
            vm.Bau.FrageKi = (anfrage, _) => Antworte(anfrage);
            vm.Bau.Sammlung = new Leersammlung();
            vm.Bau.Gleichzeitig = 1;
            await vm.LoadAsync();
        }

        [TestCleanup]
        public async Task TearDown()
        {
            vm.Bau.Dispose();
            await world.DisposeAsync();
            UserPrompt.Reset();
        }

        private sealed class Leersammlung : IBildersammlung
        {
            public Task<IReadOnlyDictionary<string, Bildtreffer>> FindeAlleAsync(IReadOnlyCollection<string> worte, CancellationToken ct)
                => Task.FromResult<IReadOnlyDictionary<string, Bildtreffer>>(new Dictionary<string, Bildtreffer>());

            public Task<Bilddaten> VorschauAsync(Bildtreffer treffer, CancellationToken ct) => throw new KiFehler("Hier gibt es keine Bilder.");
        }

        private static readonly string[] Themen = ["Ortler", "Zugspitze", "Dachstein", "Wildspitze", "Triglav", "Säntis"];

        private Task<KiEntwurfAntwort> Antworte(KiEntwurfAnfrage anfrage)
        {
            anfragen.Add(anfrage);
            var ab = (anfragen.Count - 1) * 2;

            return Task.FromResult(new KiEntwurfAntwort
            {
                VerbleibendHeute = 20 - anfragen.Count,
                Entwuerfe = anfrage.Spielfeld!.Reihen.Select((r, i) => Entwurf($"{Themen[(ab + i) % Themen.Length]} {ab}{i}", r.Nummer)).ToList(),
            });
        }

        private static KiFrageEntwurf Entwurf(string name, int reihe) => new()
        {
            Reihe = reihe, Typ = QuestionType.Default, Fragetext = $"{name}?", Bezeichnung = name, Aufloesung = $"Lösung {name}",
            Zeilen = [new KiZeile { Text = $"Hinweis {name}" }],
        };

        private KiSpielkachel Kachel(int y) => vm.Bau.Spalten[0].Kacheln.Single(k => k.Zelle.Plan.Y == y);

        [TestMethod]
        public async Task TheGapsAreFilledOnTheirCellsAndStoredOnlyWhenAccepted()
        {
            StringAssert.Contains(vm.Aufwand, "einem Aufruf");
            StringAssert.Contains(vm.Aufwand, "20 frei");
            vm.Wuensche = "Bergsteiger";

            await vm.DraftAsync();

            Assert.AreEqual((4, "Bergsteiger", true), (anfragen.Single().Anzahl, anfragen[0].Wuensche, anfragen[0].BilderSuchen), "Die Spalte hat vier leere Zellen.");
            CollectionAssert.AreEqual(new[] { (1, 200), (2, 300), (3, 400), (4, 500) },
                vm.Bau.Spalten[0].Kacheln.Select(k => (k.Zelle.Plan.Y, k.Zelle.Frage!.Points)).ToList());
            CollectionAssert.Contains(anfragen[0].Spielfeld!.Vorhanden, world.Question.Designation);
            Assert.IsTrue(vm.HasUnsavedChanges);
            Assert.AreEqual(1, aufbau.Zellen.Count(z => z.HatFrage), "Ein Entwurf liegt schon vor dem Uebernehmen auf dem Feld.");

            vm.Bau.ClearCommand.Execute(Kachel(1));
            await vm.AcceptAsync();

            Assert.IsFalse(vm.HasUnsavedChanges);
            Assert.AreEqual(4, aufbau.Zellen.Count(z => z.HatFrage));
            Assert.IsFalse(aufbau.Zellen.Single(z => z.X == 0 && z.Y == 1).HatFrage, "Der geleerte Entwurf wurde uebernommen.");
            Assert.AreEqual(3, aufbau.Pruefliste.Befunde.Count(b => b.Text.Contains("noch nicht geprüft")));
        }

        [TestMethod]
        public async Task AnotherQuestionLeavesTheOthersAlone()
        {
            await vm.DraftAsync();
            var behalten = vm.Bau.Spalten[0].Kacheln.Skip(1).Select(k => k.Titel).ToList();
            var verworfen = Kachel(1).Titel;

            await vm.Bau.RedraftAsync([Kachel(1).Zelle]);

            Assert.AreEqual(1, anfragen[1].Anzahl);
            Assert.IsTrue(anfragen[1].Spielfeld!.Vorhanden.Any(v => v.StartsWith(verworfen)), string.Join(" | ", anfragen[1].Spielfeld!.Vorhanden));
            CollectionAssert.AreEqual(behalten, vm.Bau.Spalten[0].Kacheln.Skip(1).Select(k => k.Titel).ToList());
            Assert.AreNotEqual(verworfen, Kachel(1).Titel);
        }

        [TestMethod]
        public async Task ADraftThatRepeatsAnExistingQuestionIsLeftOut()
        {
            vm.Bau.FrageKi = (a, _) => Task.FromResult(new KiEntwurfAntwort
            {
                Entwuerfe = [new KiFrageEntwurf { Reihe = 2, Typ = QuestionType.Default, Fragetext = world.Question.QuestionText, Aufloesung = "3798" }, Entwurf("Ortler", 3)],
            });

            await vm.DraftAsync();

            Assert.AreEqual((1, "Ortler?"), (vm.Bau.Fertig, Kachel(2).Fragetext));
            StringAssert.Contains(Kachel(1).Hinweis, "weggelassen");
        }

        /// <summary>Zwei Spalten, die zweite Anfrage scheitert: die Entwürfe der ersten haben schon einen Aufruf gekostet.</summary>
        [TestMethod]
        public async Task WhatArrivedBeforeAFailureStays()
        {
            aufbau.Raster.GameGridVMs.ColumnHeaderVMs[1].Text = "Vulkane";
            await vm.LoadAsync();
            vm.Bau.FrageKi = (a, _) => anfragen.Count == 0 ? Antworte(a) : throw new OperationCanceledException();

            await vm.DraftAsync();

            Assert.AreEqual(4, vm.Bau.Fertig);
            Assert.IsFalse(vm.Bau.Arbeitet);
            StringAssert.StartsWith(vm.Bau.Status, "Abgebrochen");
        }

        [TestMethod]
        public async Task AnUntickedColumnStaysEmpty()
        {
            aufbau.Raster.GameGridVMs.ColumnHeaderVMs[1].Text = "Vulkane";
            await vm.LoadAsync();
            vm.Spalten[0].Gewaehlt = false;

            await vm.DraftAsync();

            Assert.AreEqual("Vulkane", anfragen.Single().Thema);
            Assert.IsTrue(vm.Bau.Spalten[0].Kacheln.All(k => k.Zelle.Frage == null));
        }
    }
}
