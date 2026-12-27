using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Logic.Ki;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Views;
using Quizzer.Views.Spielaufbau;

namespace Quizzer.UnitTests.Views.Spielaufbau
{
    /// <summary>Der KI-Assistent des Spielaufbaus (M81) mit einer nachgestellten KI. Auf dem Feld liegt eine Frage, auf S1Z1.</summary>
    [TestClass]
    public class KiAssistentUnitTests
    {
        private readonly List<KiHilfeAnfrage> anfragen = [];
        private readonly List<KiEntwurfAnfrage> entwuerfe = [];
        private KiHilfeAntwort plan = new();
        private TestGameBuilder world = null!;
        private EditGameViewModel aufbau = null!;
        private KiAssistentViewModel vm = null!;

        [TestInitialize]
        public async Task SetUp()
        {
            UserPrompt.Current = new RecordingUserPrompt(answer: true);
            world = await TestGameBuilder.CreateAsync(QuestionType.Default);
            aufbau = new EditGameViewModel();
            await aufbau.LoadModel(world.Game.Id);
            aufbau.Raster.ColumnHeaderVMs[0].Text = "Berge";

            vm = new KiAssistentViewModel(aufbau) { FrageStatus = _ => Task.FromResult(new KiStatusDto(true, string.Empty, 20, false, "Probe-KI")) };
            vm.Umbau.FrageKi = vm.Pruefung.FrageKi = (anfrage, _) => Task.FromResult(Antworte(anfrage));
            vm.Umbau.FrageEntwurf = (anfrage, _) =>
            {
                entwuerfe.Add(anfrage);
                return Task.FromResult(new KiEntwurfAntwort
                {
                    Entwuerfe = [new KiFrageEntwurf { Typ = QuestionType.Default, Fragetext = "Wie heißt der höchste Berg Afrikas?", Bezeichnung = "Afrika", Punkte = 300, Aufloesung = "Kilimandscharo", Zeilen = [new KiZeile { Text = "Er steht in Tansania" }] }],
                });
            };
            await vm.LoadAsync();
        }

        [TestCleanup]
        public async Task TearDown()
        {
            await world.DisposeAsync();
            UserPrompt.Reset();
        }

        private KiHilfeAntwort Antworte(KiHilfeAnfrage anfrage)
        {
            anfragen.Add(anfrage);

            return anfrage.Art switch
            {
                KiHilfeArt.SpielAnweisung or KiHilfeArt.SpielPruefen => plan,
                KiHilfeArt.FragePruefen => new KiHilfeAntwort
                {
                    Befunde = [new KiBefund { Kennung = anfrage.Fragen[0].Kennung, Stufe = KiBefundstufe.Fehler, Text = "Die Höhe ist veraltet." }],
                    Einschaetzungen = [new KiEinschaetzung { Kennung = anfrage.Fragen[0].Kennung, Schwierigkeit = 9, Wissen = 20 }],
                },
                _ => new KiHilfeAntwort { Entwurf = Umgeschrieben(anfrage.Fragen[0].Frage), Text = "Leichter gefragt." },
            };
        }

        private static KiFrageEntwurf Umgeschrieben(KiFrageEntwurf alt) => new()
        {
            Typ = alt.Typ, Fragetext = "Wie heißt der höchste Berg Österreichs?", Bezeichnung = alt.Bezeichnung, Kurz = alt.Kurz, Punkte = alt.Punkte,
            Schwierigkeit = alt.Schwierigkeit, Aufloesung = "Großglockner", Zeilen = alt.Zeilen,
        };

        private Quizzer.DataModels.Models.Base.GameGridCoordinate Zelle(int x, int y) => aufbau.Zellen.Single(z => z.X == x && z.Y == y);

        [TestMethod]
        public async Task TheWholeGameIsCheckedInOneCallWithoutThePlayers()
        {
            plan = new KiHilfeAntwort
            {
                Text = "Ein solider Abend.",
                Befunde = [new KiBefund { Kennung = "S1Z1", Text = "Passt nicht zur Spalte." }, new KiBefund { Kennung = "S99Z1", Text = "Alles aus einer Zeit." }],
            };

            await vm.Pruefung.PruefenAsync();

            var stand = anfragen.Single().Stand!;
            StringAssert.Contains(stand, world.Question.QuestionText);
            StringAssert.Contains(stand, "3798 Meter", "Ohne Lösung sähe die KI nicht, was sich doppelt.");
            Assert.IsFalse(world.Players.Any(p => stand.Contains(p.DisplayName)), "Die Mitspieler gehen niemanden etwas an.");

            Assert.AreEqual("Ein solider Abend.", vm.Pruefung.Gesamteindruck);
            CollectionAssert.AreEqual(new[] { "„Berge“, Zeile 1", "Ganzes Spiel" }, vm.Pruefung.Befunde.Select(b => b.Ort).ToList());
            StringAssert.Contains(vm.Lauf.Status, "2 Beanstandungen");
        }

        [TestMethod]
        public async Task EachQuestionIsCheckedOnlyWhenAsked()
        {
            StringAssert.Contains(vm.Pruefung.Aufwand, "einen Aufruf");
            vm.Pruefung.AuchEinzeln = true;
            StringAssert.Contains(vm.Pruefung.Aufwand, "2 Aufrufe");

            await vm.Pruefung.PruefenAsync();

            Assert.AreEqual(2, anfragen.Count);
            Assert.AreEqual("S1Z1", anfragen[1].Fragen.Single().Kennung);
            Assert.AreEqual(2, vm.Pruefung.Befunde.Count, "Der Faktenfehler und die unpassende Stufe.");
            StringAssert.Contains(vm.Pruefung.Befunde[1].Befund.Text, "Stufe 9");
        }

        [TestMethod]
        public async Task OnlyTickedFindingsAreHandedOver()
        {
            plan = new KiHilfeAntwort { Befunde = [new KiBefund { Kennung = "S1Z1", Text = "Zu schwer." }, new KiBefund { Text = "Zu eintönig." }] };
            await vm.Pruefung.PruefenAsync();
            vm.Pruefung.Befunde[1].Gewaehlt = false;

            await ((AsyncRelayCommand)vm.Pruefung.BehebenCommand).ExecuteAsync(null);

            Assert.AreEqual(KiHilfeArt.SpielAnweisung, anfragen[^1].Art);
            StringAssert.Contains(anfragen[^1].Anweisung!, "S1Z1: Zu schwer.");
            Assert.IsFalse(anfragen[^1].Anweisung!.Contains("eintönig"));
        }

        [TestMethod]
        public async Task AnInstructionChangesNothingUntilItIsAccepted()
        {
            plan = new KiHilfeAntwort
            {
                Text = "Ich ordne um.",
                Schritte =
                [
                    new() { Aktion = KiSpielaktion.Spielname, Text = "Bergabend" },
                    new() { Aktion = KiSpielaktion.Ueberschrift, Spalte = 1, Text = "Gipfel" },
                    new() { Aktion = KiSpielaktion.Verlegen, Zelle = "S1Z1", Ziel = "S1Z3" },
                    new() { Aktion = KiSpielaktion.FrageAendern, Zelle = "S1Z1", Text = "leichter" },
                    new() { Aktion = KiSpielaktion.NeueFrage, Zelle = "S1Z1", Text = "Afrika" },
                    new() { Aktion = KiSpielaktion.Leeren, Zelle = "S1Z2" },
                ],
            };

            await vm.Umbau.AnweisenAsync("Mach was");

            Assert.AreEqual(6, vm.Umbau.Zeilen.Count);
            Assert.IsFalse(vm.Umbau.Zeilen[5].Geht, "Auf der leeren Zelle gibt es nichts wegzunehmen.");
            Assert.IsTrue(vm.Umbau.Zeilen.Take(5).All(z => z.Bereit && z.Gewaehlt), string.Join(" | ", vm.Umbau.Zeilen.Select(z => z.Zusatz)));
            Assert.IsTrue(vm.Umbau.Zeilen[3].Aenderungen.Any(a => a.Nachher.Contains("Großglockner")));
            StringAssert.Contains(vm.Umbau.Zeilen[4].Inhalt, "Kilimandscharo");
            Assert.IsTrue(vm.HasUnsavedChanges);
            Assert.IsTrue(Zelle(0, 0).HatFrage, "Vor dem Übernehmen liegt alles, wo es lag.");
            Assert.AreEqual("Berge", aufbau.Raster.ColumnHeaderVMs[0].Text);
            Assert.IsFalse(vm.Pruefung.OeffnenCommand.CanExecute(null), "Der Vorschlag meint den Stand davor.");

            await vm.Umbau.UebernehmenAsync();

            Assert.AreEqual("Bergabend", aufbau.Designation);
            Assert.AreEqual("Gipfel", aufbau.Raster.ColumnHeaderVMs[0].Text);
            Assert.AreEqual("Afrika", Zelle(0, 0).QuestionBase!.Designation);
            Assert.AreEqual(world.Question.Id, Zelle(0, 2).QuestionBaseId);
            Assert.IsFalse(vm.HasUnsavedChanges);

            using var questions = new QuestionBasesController();
            var frage = (await questions.GetAsync(world.Question.Id))!;
            Assert.AreEqual("Wie heißt der höchste Berg Österreichs?", frage.QuestionText);
            Assert.IsTrue(frage.KiUngeprueft, "Was die KI schreibt, prüft jemand nach.");
        }

        [TestMethod]
        public async Task WhatIsUntickedDoesNotHappen()
        {
            plan = new KiHilfeAntwort
            {
                Schritte = [new() { Aktion = KiSpielaktion.Leeren, Zelle = "S1Z1" }, new() { Aktion = KiSpielaktion.Ueberschrift, Spalte = 2, Text = "Seen" }],
            };
            await vm.Umbau.AnweisenAsync("Mach was");
            vm.Umbau.Zeilen[0].Gewaehlt = false;

            await vm.Umbau.UebernehmenAsync();

            Assert.IsTrue(Zelle(0, 0).HatFrage);
            Assert.AreEqual("Seen", aufbau.Raster.ColumnHeaderVMs[1].Text);
        }

        /// <summary>Jede Frage ist ein Aufruf: sechs auf einmal soll jemand wollen.</summary>
        [TestMethod]
        public async Task ManyQuestionsWaitForAGoAhead()
        {
            plan = new KiHilfeAntwort
            {
                Schritte = [.. Enumerable.Range(1, KiUmbau.SofortBis + 1).Select(i => new KiSpielschritt { Aktion = KiSpielaktion.NeueFrage, Zelle = $"S{(i - 1) / 5 + 1}Z{(i - 1) % 5 + 1}", Text = "Berge" })],
            };

            await vm.Umbau.AnweisenAsync("Alles neu");

            Assert.AreEqual(0, entwuerfe.Count);
            Assert.AreEqual(System.Windows.Visibility.Visible, vm.Umbau.AusarbeitenVisibility);
            Assert.IsFalse(vm.Umbau.UebernehmenCommand.CanExecute(null));

            foreach (var zeile in vm.Umbau.Zeilen.Skip(2))
                zeile.Gewaehlt = false;

            Assert.AreEqual("2 Fragen ausarbeiten", vm.Umbau.AusarbeitenText);
            await vm.Umbau.AusarbeitenAsync();

            Assert.AreEqual(2, entwuerfe.Count);
            Assert.IsTrue(vm.Umbau.UebernehmenCommand.CanExecute(null));
        }

        [TestMethod]
        public async Task WhatIsReadyStaysWhenTheNextQuestionFails()
        {
            plan = new KiHilfeAntwort
            {
                Schritte = [new() { Aktion = KiSpielaktion.NeueFrage, Zelle = "S1Z2", Text = "A" }, new() { Aktion = KiSpielaktion.NeueFrage, Zelle = "S1Z3", Text = "B" }],
            };
            var erster = vm.Umbau.FrageEntwurf;
            vm.Umbau.FrageEntwurf = (a, ct) => entwuerfe.Count == 0 ? erster(a, ct) : throw new KiFehler("Das Tageslimit ist erreicht.");

            await vm.Umbau.AnweisenAsync("Zwei neue");

            Assert.IsTrue(vm.Umbau.Zeilen[0].Bereit);
            Assert.IsFalse(vm.Umbau.Zeilen[1].Bereit);
            StringAssert.Contains(vm.Lauf.Status, "Tageslimit");
            Assert.IsTrue(vm.Umbau.UebernehmenCommand.CanExecute(null), "Was fertig ist, hat einen Aufruf gekostet und lässt sich übernehmen.");
        }

        [TestMethod]
        public async Task AnUnusableAnswerExplainsItselfAtItsStep()
        {
            plan = new KiHilfeAntwort { Schritte = [new() { Aktion = KiSpielaktion.FrageAendern, Zelle = "S1Z1", Text = "x" }] };
            vm.Umbau.FrageKi = (a, _) => Task.FromResult(a.Art == KiHilfeArt.SpielAnweisung ? plan : new KiHilfeAntwort { Text = "Dazu weiß ich zu wenig." });

            await vm.Umbau.AnweisenAsync("Ändern");

            Assert.IsFalse(vm.Umbau.Zeilen[0].Gewaehlt);
            StringAssert.Contains(vm.Umbau.Zeilen[0].Zusatz, "zu wenig");
            Assert.IsFalse(vm.Umbau.UebernehmenCommand.CanExecute(null));
        }
    }
}
