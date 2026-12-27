using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Helpers;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Logic.Ki;
using Quizzer.Views.QuestionTypes;

namespace Quizzer.UnitTests.Views.QuestionTypes
{
    /// <summary>M81: die KI prüft und überarbeitet die Frage im Editor - geändert wird erst auf Klick, und es gibt einen Weg zurück.</summary>
    [TestClass]
    public class KiDurchsichtUnitTests
    {
        private readonly List<KiHilfeAnfrage> anfragen = [];
        private KiHilfeAntwort antwort = new();
        private RecordingUserPrompt rueckfrage = null!;
        private IUserPrompt vorher = null!;

        [TestInitialize]
        public void SetUp()
        {
            vorher = UserPrompt.Current;
            UserPrompt.Current = rueckfrage = new RecordingUserPrompt(answer: false);
        }

        [TestCleanup]
        public void TearDown() => UserPrompt.Current = vorher;

        private EditQuestionViewModel Editor()
        {
            var frage = Factory.CreateNewQuestion(QuestionType.MultipleChoice);
            frage.Id = Guid.NewGuid();
            frage.QuestionText = "Hauptstadt von Australien?";
            frage.Designation = frage.DesignationShort = "Australien";
            (frage.Points, frage.MinusPoints, frage.Difficulty) = (200, 100, Difficulty.Level2);

            var vm = new EditQuestionViewModel { Question = frage };
            Tippe(vm, "Canberra", "Sydney", "Melbourne");
            vm.Zeileneditor!.Zeilen[0].IstRichtig = true;
            vm.Zeileneditor.Abschluss!.Text = "Canberra";
            vm.Durchsicht.FrageKi = (a, _) =>
            {
                anfragen.Add(a);
                return Task.FromResult(antwort);
            };
            return vm;
        }

        private static void Tippe(EditQuestionViewModel vm, params string[] texte)
        {
            for (var i = 0; i < texte.Length; i++)
                vm.Zeileneditor!.Zeilen[i].Text = texte[i];
        }

        private static string[] Texte(EditQuestionViewModel vm)
            => vm.Zeileneditor!.Zeilen.Where(z => !string.IsNullOrWhiteSpace(z.Text)).Select(z => z.Text).ToArray();

        private KiFrageEntwurf Vorschlag(params string[] texte) => new()
        {
            Typ = QuestionType.MultipleChoice, Fragetext = "Wie heißt die Hauptstadt Australiens?", Bezeichnung = "Australien", Kurz = "Australien",
            Punkte = 200, Schwierigkeit = 2, Aufloesung = "Canberra",
            Zeilen = texte.Select((t, i) => new KiZeile { Text = t, Richtig = i == 0 }).ToList(),
        };

        [TestMethod]
        public async Task TheCheckReadsWhatIsOnScreenAndChangesNothing()
        {
            var vm = Editor();
            antwort = new KiHilfeAntwort
            {
                Befunde = [new() { Kennung = "frage", Stufe = KiBefundstufe.Warnung, Text = "Sydney halten viele für richtig.", Vorschlag = "Das ist gewollt." }],
                Einschaetzungen = [new() { Kennung = "frage", Fakten = KiFaktenurteil.Stimmt, Wissen = 55, Schwierigkeit = 4 }],
                VerbleibendHeute = 9,
            };

            await vm.Durchsicht.PruefenAsync();

            CollectionAssert.AreEqual(new[] { "Canberra", "Sydney", "Melbourne" }, anfragen.Single().Fragen.Single().Frage.Zeilen.Select(z => z.Text).ToArray(), "Getipptes zählt, auch ungespeichert.");
            Assert.AreEqual("Achtung", vm.Durchsicht.Befunde.Single().Stufe);
            StringAssert.Contains(vm.Durchsicht.Einschaetzung, "55 von 100");
            StringAssert.Contains(vm.Durchsicht.Lauf.Status, "Eine Beanstandung · heute noch 9 Aufrufe");
            Assert.AreEqual(Difficulty.Level2, vm.Question!.Difficulty);

            vm.Durchsicht.StufeCommand.Execute(null);
            Assert.AreEqual(Difficulty.Level4, vm.Question.Difficulty);
            CollectionAssert.AreEqual(new[] { "Canberra", "Sydney", "Melbourne" }, Texte(vm));
        }

        [TestMethod]
        public async Task ARevisionWaitsForTheClickAndCanBeUndone()
        {
            var vm = Editor();
            var schritt = vm.Zeileneditor!.Zeilen[0].Schritt;
            antwort = new KiHilfeAntwort { Entwurf = Vorschlag("Canberra", "Perth", "Melbourne"), Text = "Perth statt Sydney." };

            await vm.Durchsicht.UeberarbeiteAsync("andere Städte");

            Assert.AreEqual("andere Städte", anfragen.Single().Anweisung);
            CollectionAssert.AreEqual(new[] { "Frage", "Antwort 2" }, vm.Durchsicht.Aenderungen.Select(a => a.Feld).ToArray());
            Assert.AreEqual("Hauptstadt von Australien?", vm.Fragetext);

            vm.Durchsicht.UebernehmenCommand.Execute(null);

            Assert.AreEqual("Wie heißt die Hauptstadt Australiens?", vm.Fragetext);
            CollectionAssert.AreEqual(new[] { "Canberra", "Perth", "Melbourne" }, Texte(vm));
            Assert.AreSame(schritt, vm.Zeileneditor!.Zeilen[0].Schritt, "Der Schritt bleibt derselbe, sonst löschte ihn das Speichern.");
            Assert.IsTrue(vm.Question!.KiUngeprueft);
            Assert.AreEqual(0, rueckfrage.Confirms.Count);

            vm.Durchsicht.RueckgaengigCommand.Execute(null);

            Assert.AreEqual("Hauptstadt von Australien?", vm.Fragetext);
            CollectionAssert.AreEqual(new[] { "Canberra", "Sydney", "Melbourne" }, Texte(vm));
            Assert.IsFalse(vm.Question.KiUngeprueft);
            Assert.AreEqual(System.Windows.Visibility.Collapsed, vm.Durchsicht.RueckgaengigVisibility);
        }

        /// <summary>Wer weitertippt, während der Vorschlag dasteht, verliert das nicht still.</summary>
        [TestMethod]
        public async Task TypingAfterTheProposalAsksBeforeItIsOverwritten()
        {
            var vm = Editor();
            antwort = new KiHilfeAntwort { Entwurf = Vorschlag("Canberra", "Perth", "Melbourne") };
            await vm.Durchsicht.UeberarbeiteAsync("andere Städte");
            vm.Fragetext = "Meine eigene Fassung?";

            vm.Durchsicht.UebernehmenCommand.Execute(null);

            Assert.AreEqual(1, rueckfrage.Confirms.Count);
            Assert.AreEqual("Meine eigene Fassung?", vm.Fragetext);
        }

        [TestMethod]
        public async Task FixingTheFindingsSendsExactlyThem()
        {
            var vm = Editor();
            antwort = new KiHilfeAntwort { Befunde = [new() { Text = "Zu leicht." }, new() { Text = "Sydney falsch geschrieben.", Vorschlag = "Sydney" }] };
            await vm.Durchsicht.PruefenAsync();
            antwort = new KiHilfeAntwort { Text = "Das geht hier nicht." };

            await ((AsyncRelayCommand)vm.Durchsicht.BehebenCommand).ExecuteAsync(null);

            StringAssert.Contains(anfragen[1].Anweisung, "1. Zu leicht.\n2. Sydney falsch geschrieben. Vorschlag: Sydney");
            Assert.AreEqual("Das geht hier nicht.", vm.Durchsicht.Lauf.Status);
        }

        [TestMethod]
        public async Task AnotherQuestionStartsCleanAndErrorsStayInTheLine()
        {
            var vm = Editor();
            antwort = new KiHilfeAntwort { Einschaetzungen = [new() { Kennung = "frage", Wissen = 5 }], Entwurf = Vorschlag("Canberra", "Perth") };
            await vm.Durchsicht.PruefenAsync();
            await vm.Durchsicht.UeberarbeiteAsync("anders");
            Assert.AreEqual(System.Windows.Visibility.Visible, vm.Durchsicht.VorschlagVisibility);

            vm.Question = Factory.CreateNewQuestion(QuestionType.Default);

            Assert.AreEqual(System.Windows.Visibility.Collapsed, vm.Durchsicht.VorschlagVisibility);
            Assert.AreEqual(string.Empty, vm.Durchsicht.Einschaetzung + vm.Durchsicht.Lauf.Status);
            Assert.IsTrue(vm.Durchsicht.Wuensche.Any(w => w.Name == "Mehr Hinweise"));
            Assert.IsFalse(vm.Durchsicht.PruefenCommand.CanExecute(null), "Ohne Fragetext gibt es nichts zu prüfen.");

            vm.Question.QuestionText = "Neu?";
            vm.Durchsicht.FrageKi = (_, _) => throw new KiFehler("Heute ist Schluss.");
            await vm.Durchsicht.PruefenAsync();
            Assert.AreEqual("Heute ist Schluss.", vm.Durchsicht.Lauf.Status);
            Assert.IsFalse(vm.Durchsicht.Lauf.Arbeitet);
        }
    }
}
