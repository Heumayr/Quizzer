using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Logic.Ki;
using Quizzer.Views;
using Quizzer.Views.Fragenkatalog;
using System.Windows;

namespace Quizzer.UnitTests.Views.Fragenkatalog
{
    /// <summary>„Mit KI prüfen …" in der Fragenliste (M81): zwölf gespeicherte Entwürfe und eine nachgestellte KI.</summary>
    [TestClass]
    public class KiFragenpruefungUnitTests
    {
        private readonly Category kategorie = new() { Id = Guid.NewGuid(), Designation = "Prüfung " + Guid.NewGuid().ToString("N")[..6] };
        private readonly Player anderer = new() { Id = Guid.NewGuid(), Designation = "Anderer " + Guid.NewGuid().ToString("N")[..6] };
        private readonly List<KiHilfeAnfrage> anfragen = [];
        private List<QuestionBase> fragen = [];
        private Func<KiHilfeAnfrage, KiHilfeAntwort> antwort = _ => new KiHilfeAntwort();
        private Func<QuestionBase, Task> bearbeite = _ => Task.CompletedTask;

        [TestInitialize]
        public async Task SetUp()
        {
            UserPrompt.Current = new RecordingUserPrompt(answer: true);

            using (var ctrl = new CategoriesController())
            {
                await ctrl.InsertAsync(kategorie);
                await ctrl.SaveChangesAsync();
            }

            fragen = [.. Enumerable.Range(1, 12).Select(Frage)];
            using var fragenCtrl = new QuestionBasesController();

            foreach (var frage in fragen)
                await fragenCtrl.SaveWithStepsAsync(frage);

            await fragenCtrl.SaveChangesAsync();
        }

        [TestCleanup]
        public async Task TearDown()
        {
            Schreibrecht.MitgliedFuerTests = null;

            using (var ctrl = new QuestionBasesController())
            {
                foreach (var frage in await ctrl.GetManyAsync(fragen.Select(f => f.Id)))
                    await ctrl.DeleteAsync(frage.Key);

                await ctrl.SaveChangesAsync();
            }

            using (var ctrl = new CategoriesController())
            {
                await ctrl.DeleteAsync(kategorie.Id);
                await ctrl.SaveChangesAsync();
            }

            using (var ctrl = new PlayersController())
            {
                if (await ctrl.GetAsync(anderer.Id) != null)
                    await ctrl.DeleteAsync(anderer.Id);

                await ctrl.SaveChangesAsync();
            }

            UserPrompt.Reset();
        }

        private QuestionBase Frage(int nummer)
        {
            var frage = new DefaultQuestion
            {
                Id = Guid.NewGuid(), Designation = $"Berg {nummer}", QuestionText = $"Welcher Berg ist Nummer {nummer}?", Points = 100, CategoryId = kategorie.Id, KiUngeprueft = true,
            };
            frage.Steps.Add(new QuestionStepResource { Id = Guid.NewGuid(), QuestionBaseId = frage.Id, SequenceNumber = 1, StepText = $"Hinweis {nummer}" });
            frage.Steps.Add(new QuestionStepResource { Id = Guid.NewGuid(), QuestionBaseId = frage.Id, SequenceNumber = 2, IsFinish = true, StepText = $"Gipfel {nummer}" });
            return frage;
        }

        /// <summary>Wie aus der Liste: ohne Schritte.</summary>
        private KiFragenpruefungViewModel Vm(params QuestionBase[] dazu) => new(
            [.. fragen.Select(f => new DefaultQuestion { Id = f.Id, Designation = f.Designation, KiUngeprueft = true }), .. dazu], f => bearbeite(f))
        {
            FrageKi = (anfrage, _) =>
            {
                anfragen.Add(anfrage);
                return Task.FromResult(antwort(anfrage));
            },
        };

        private async Task<QuestionBase> GeladenAsync(int nummer)
        {
            using var ctrl = new QuestionBasesController();
            return (await ctrl.GetAsync(fragen[nummer - 1].Id))!;
        }

        [TestMethod]
        public async Task TenQuestionsGoInOneCallAndEveryAnswerFindsItsQuestion()
        {
            antwort = a => new KiHilfeAntwort
            {
                Befunde = [new() { Kennung = a.Fragen[^1].Kennung, Stufe = KiBefundstufe.Fehler, Text = $"Zu {a.Fragen[^1].Frage.Bezeichnung}" }],
                Einschaetzungen = [.. a.Fragen.Select((f, i) => new KiEinschaetzung
                {
                    Kennung = f.Kennung, Fakten = f.Frage.Bezeichnung == "Berg 4" ? KiFaktenurteil.Unsicher : KiFaktenurteil.Stimmt, Wissen = 40 + i, Schwierigkeit = 3,
                })],
            };
            var vm = Vm();
            StringAssert.Contains(vm.Lauf.Status, "2 Aufrufe");

            await vm.PruefenAsync();

            CollectionAssert.AreEqual(new[] { 10, 2 }, anfragen.Select(a => a.Fragen.Count).ToArray());
            CollectionAssert.AreEqual(new[] { "Zu Berg 10" }, vm.Zeilen[9].Befunde.Select(b => b.Text).ToArray());
            CollectionAssert.AreEqual(new[] { "Zu Berg 12" }, vm.Zeilen[11].Befunde.Select(b => b.Text).ToArray());
            StringAssert.Contains(vm.Zeilen[10].Einschaetzung, "40 von 100");
            StringAssert.Contains(vm.Lauf.Status, "3 Fragen solltest");

            Assert.AreEqual("Welcher Berg ist Nummer 1?", vm.Zeilen[0].Text);
            StringAssert.Contains(vm.Zeilen[0].Loesung, "Auflösung: Gipfel 1");
            Assert.IsFalse(vm.Zeilen.Any(z => z.Gewaehlt), "Was die KI gut findet, hat noch niemand nachgesehen.");

            vm.UnauffaelligeAusblenden = true;
            CollectionAssert.AreEqual(new[] { "Berg 4", "Berg 10", "Berg 12" }, vm.Zeilen.Where(z => z.Visibility == Visibility.Visible).Select(z => z.Frage.Designation).ToArray());
        }

        [TestMethod]
        public async Task AfterAFailureOnlyTheRestIsAskedAgain()
        {
            antwort = _ => anfragen.Count == 2 ? throw new KiFehler("Tageslimit erreicht.") : new KiHilfeAntwort();
            var vm = Vm();

            await vm.PruefenAsync();
            Assert.AreEqual("Tageslimit erreicht.", vm.Lauf.Status);
            Assert.AreEqual(10, vm.Zeilen.Count(z => z.IstGeprueft));

            await vm.PruefenAsync();
            CollectionAssert.AreEqual(new[] { "Berg 11", "Berg 12" }, anfragen[2].Fragen.Select(f => f.Frage.Bezeichnung).ToArray());
            Assert.IsFalse(vm.PruefenCommand.CanExecute(null));
        }

        [TestMethod]
        public async Task AnEditedQuestionHasToBeCheckedAgain()
        {
            var vm = Vm();
            await vm.PruefenAsync();

            await vm.OeffneAsync(vm.Zeilen[0]);
            Assert.IsTrue(vm.Zeilen[0].IstGeprueft, "Nur angesehen: das Ergebnis gilt noch.");

            bearbeite = async f =>
            {
                using var ctrl = new QuestionBasesController();
                var frage = (await ctrl.GetAsync(f.Id))!;
                frage.QuestionText = "Welcher Berg ist der höchste?";
                await ctrl.SaveWithStepsAsync(frage);
                await ctrl.SaveChangesAsync();
            };
            await vm.OeffneAsync(vm.Zeilen[0]);

            Assert.IsFalse(vm.Zeilen[0].IstGeprueft);
            Assert.AreEqual("Welcher Berg ist der höchste?", vm.Zeilen[0].Text);
            Assert.IsTrue(vm.PruefenCommand.CanExecute(null));
        }

        [TestMethod]
        public async Task ADeletedQuestionDisappears()
        {
            var vm = Vm();
            bearbeite = async f =>
            {
                using var ctrl = new QuestionBasesController();
                await ctrl.DeleteAsync(f.Id);
                await ctrl.SaveChangesAsync();
            };

            await vm.OeffneAsync(vm.Zeilen[3]);

            Assert.AreEqual(11, vm.Zeilen.Count);
            Assert.AreEqual("11 Fragen mit KI prüfen", vm.Ueberschrift);
        }

        [TestMethod]
        public async Task OnlyTickedQuestionsCountAsChecked()
        {
            using (var ctrl = new PlayersController())
            {
                await ctrl.InsertAsync(anderer);
                await ctrl.SaveChangesAsync();
            }

            using (var ctrl = new QuestionBasesController())
            {
                var fremd = (await ctrl.GetAsync(fragen[1].Id))!;
                fremd.OwnerPlayerId = anderer.Id;
                await ctrl.SaveWithStepsAsync(fremd);
                await ctrl.SaveChangesAsync();
            }

            Schreibrecht.MitgliedFuerTests = Guid.NewGuid();
            var vm = Vm();
            vm.Zeilen[0].Gewaehlt = vm.Zeilen[1].Gewaehlt = true;

            await vm.BestaetigeAsync();

            Assert.IsFalse((await GeladenAsync(1)).KiUngeprueft);
            Assert.IsTrue((await GeladenAsync(2)).KiUngeprueft, "Sie gehört jemand anderem.");
            Assert.IsTrue((await GeladenAsync(3)).KiUngeprueft, "Sie war nicht angehakt.");
            CollectionAssert.AreEqual(new[] { Visibility.Collapsed, Visibility.Visible }, vm.Zeilen.Take(2).Select(z => z.WahlVisibility).ToArray());
            StringAssert.Contains(vm.Lauf.Status, "Eine Frage ist als geprüft gekennzeichnet");
            StringAssert.Contains(vm.Lauf.Status, "1 gehören anderen");
        }

        [TestMethod]
        public void MinigamesHaveNothingToCheck()
        {
            Assert.AreEqual(12, Vm(new MinigameQuestion { Id = Guid.NewGuid(), Designation = "Reaktion" }).Zeilen.Count);

            var leer = new KiFragenpruefungViewModel([new MinigameQuestion { Id = Guid.NewGuid() }], bearbeite);
            Assert.IsFalse(leer.PruefenCommand.CanExecute(null));
            StringAssert.Contains(leer.Lauf.Status, "nichts zu prüfen");
        }

        [TestMethod]
        public void AHugeListIsCutAndSaysSo()
        {
            var vm = new KiFragenpruefungViewModel([.. Enumerable.Range(0, 205).Select(_ => new DefaultQuestion { Id = Guid.NewGuid() })], bearbeite);

            Assert.AreEqual(200, vm.Zeilen.Count);
            StringAssert.Contains(vm.Lauf.Status, "20 Aufrufe");
            StringAssert.Contains(vm.Lauf.Status, "5 weitere");
        }

        [TestMethod]
        public void WithoutASelectionEverythingTheListShowsIsTaken()
        {
            var liste = new QuestionsViewModel();
            liste.Uebernimm(fragen);
            Assert.AreEqual(12, liste.ZuPruefen.Count);

            liste.Filter.Text = "Berg 1";
            CollectionAssert.AreEquivalent(new[] { "Berg 1", "Berg 10", "Berg 11", "Berg 12" }, liste.ZuPruefen.Select(f => f.Designation).ToArray());

            liste.SelectedQuestions.Add(fragen[0]);
            Assert.AreEqual("Berg 1", liste.ZuPruefen.Single().Designation);
        }
    }
}
