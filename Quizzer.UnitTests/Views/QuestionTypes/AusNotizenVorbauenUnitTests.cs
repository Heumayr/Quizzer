using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Helpers;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Logic.Bilder;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Logic.Ki;
using Quizzer.Views.QuestionTypes;
using SkiaSharp;
using System.IO;

namespace Quizzer.UnitTests.Views.QuestionTypes
{
    /// <summary>M77: Stichworte hinein, die Frage samt Bildern steht im Editor.</summary>
    [TestClass]
    public class AusNotizenVorbauenUnitTests
    {
        private sealed class Suche : IBildersuche
        {
            public List<string> Worte { get; } = [];
            public HashSet<string> Leer { get; } = [];
            public TaskCompletionSource? Halt { get; set; }

            private static Bilddaten Png()
            {
                using var bild = new SKBitmap(8, 8);
                using var daten = SKImage.FromBitmap(bild).Encode(SKEncodedImageFormat.Png, 100);
                return new Bilddaten("image/png", daten.ToArray());
            }

            public Task<IReadOnlyList<Bildtreffer>> SucheAsync(string worte, CancellationToken ct)
            {
                Worte.Add(worte);
                Bildtreffer T(string n) => new("commons.wikimedia.org", $"File:{worte} {n}.png", new Uri("https://upload.wikimedia.org/x.png"), "Anna", "CC0", "https://commons.wikimedia.org/wiki/x");
                return Task.FromResult<IReadOnlyList<Bildtreffer>>(Leer.Contains(worte) ? [] : [T("eins"), T("zwei")]);
            }

            public Task<Bilddaten> VorschauAsync(Bildtreffer treffer, CancellationToken ct) => Task.FromResult(Png());

            public async Task<Bilddaten> LadeAsync(Bildtreffer treffer, CancellationToken ct)
            {
                if (Halt != null)
                    await Halt.Task;

                return Png();
            }
        }

        private readonly Suche suche = new();
        private readonly List<KiEntwurfAnfrage> anfragen = [];
        private KiFrageEntwurf entwurf = null!;
        private RecordingUserPrompt rueckfrage = null!;
        private IUserPrompt vorher = null!;
        private string alterOrdner = null!;
        private string ordner = null!;

        [TestInitialize]
        public void SetUp()
        {
            vorher = UserPrompt.Current;
            UserPrompt.Current = rueckfrage = new RecordingUserPrompt(answer: true);
            alterOrdner = Settings.FilePathQuizzer;
            ordner = Path.Combine(Path.GetTempPath(), "quizzer-notizen-" + Guid.NewGuid().ToString("N"));
            Settings.FilePathQuizzer = ordner;
        }

        [TestCleanup]
        public void TearDown()
        {
            UserPrompt.Current = vorher;
            Settings.FilePathQuizzer = alterOrdner;
            if (Directory.Exists(ordner))
                Directory.Delete(ordner, recursive: true);
        }

        private EditQuestionViewModel Editor(QuestionType typ = QuestionType.Default)
        {
            var frage = Factory.CreateNewQuestion(typ);
            frage.Points = 100;
            var vm = new EditQuestionViewModel { Question = frage };
            vm.Categories = [new Category { Id = Guid.NewGuid(), Designation = "Bauwerke" }, new Category { Id = Guid.NewGuid(), Designation = "Länder" }];
            vm.SelectedCategory = vm.Categories[0];
            vm.Ki.Bilder.Suche = suche;
            vm.Ki.FrageKi = (a, _) =>
            {
                anfragen.Add(a);
                return Task.FromResult(new KiEntwurfAntwort { Entwuerfe = [entwurf] });
            };
            return vm;
        }

        private static KiFrageEntwurf Buzzer() => new()
        {
            Typ = QuestionType.Default, Fragetext = "Welches Bauwerk ist gesucht?", Bezeichnung = "Eiffelturm", Punkte = 300, Schwierigkeit = 3,
            Zeilen = [new() { Text = "Es sollte nur 20 Jahre stehen." }, new() { Text = "Es steht in Paris." }],
            Aufloesung = "Der Eiffelturm", Loesungsbild = "Eiffelturm",
        };

        private static KiFrageEntwurf Flaggen() => new()
        {
            Typ = QuestionType.MultipleChoice, Fragetext = "Welche Flagge gehört zu Peru?", Kategorie = "länder", Punkte = 200, Schwierigkeit = 2,
            Zeilen = [new() { Text = "A", Richtig = true, Bildsuche = "Flagge Perus" }, new() { Text = "B", Bildsuche = "Flagge Kubas" }],
            Aufloesung = "Rot-weiß-rot",
        };

        [TestMethod]
        public async Task ABuzzerQuestionComesWithStagesPointsAndAPictureAtTheAnswer()
        {
            entwurf = Buzzer();
            var vm = Editor(QuestionType.MultipleChoice);
            vm.Ki.Notizen = "Buzzer, gesucht Eiffelturm, siehe https://de.wikipedia.org/wiki/Eiffelturm.";

            await vm.Ki.VorbauenAsync();
            await vm.Ki.Bildlauf;

            var anfrage = anfragen.Single();
            Assert.IsNull(anfrage.Typ, "Der Typ der letzten Frage darf die KI nicht binden.");
            Assert.IsTrue(anfrage.AusNotizen && anfrage.BilderSuchen);
            CollectionAssert.AreEqual(new[] { "https://de.wikipedia.org/wiki/Eiffelturm" }, anfrage.Links);
            Assert.AreEqual("Bauwerke", anfrage.Vorauswahl);

            Assert.AreEqual(QuestionType.Default, vm.Question!.Typ);
            Assert.AreEqual(300, vm.Question.Points);
            Assert.AreEqual(2, vm.Zeileneditor!.Zeilen.Count(z => !z.IstLeer));
            Assert.IsTrue(vm.Zeileneditor.Abschluss!.HatMedium, vm.Ki.Bilder.Stellen.Single().Status);
            Assert.IsTrue(File.Exists(Path.Combine(Settings.ResourceRootFolder, vm.Zeileneditor.Abschluss.Schritt.ResourceFileName)));
            StringAssert.Contains(vm.Question.Notes, "CC0");
            Assert.IsTrue(vm.IstNeu, "Der Entwurf muss sich noch einmal vorbauen und im Typ wechseln lassen.");
            Assert.AreEqual(0, rueckfrage.Confirms.Count);
        }

        [TestMethod]
        public async Task EveryAnswerGetsItsPictureAndAClickSwapsItWithItsCredit()
        {
            entwurf = Flaggen();
            var vm = Editor();
            vm.Ki.Notizen = "MC Flaggen, Peru";

            await vm.Ki.VorbauenAsync();
            await vm.Ki.Bildlauf;

            Assert.AreEqual("Länder", vm.SelectedCategory!.Designation, "Die KI hat eine passende Kategorie genannt.");
            Assert.IsTrue(vm.Zeileneditor!.Zeilen.Where(z => !z.IstLeer).All(z => z.HatMedium));

            var stelle = vm.Ki.Bilder.Stellen[0];
            var zeile = vm.Zeileneditor.Zeilen[0].Schritt;
            var alt = zeile.ResourceFileName;
            await vm.Ki.Bilder.WaehleAsync(stelle, stelle.Kacheln[1]);

            Assert.AreNotEqual(alt, zeile.ResourceFileName);
            Assert.IsTrue(stelle.Kacheln[1].IstGewaehlt && !stelle.Kacheln[0].IstGewaehlt);
            StringAssert.Contains(vm.Question!.Notes, "Flagge Perus zwei");
            Assert.IsFalse(vm.Question.Notes.Contains("Flagge Perus eins"));

            stelle.EntferneCommand.Execute(null);
            Assert.IsFalse(vm.Zeileneditor.Zeilen[0].HatMedium);
            Assert.IsFalse(vm.Question.Notes.Contains("Flagge Perus"));
            StringAssert.Contains(vm.Question.Notes, "Flagge Kubas");
        }

        [TestMethod]
        public async Task ARevealQuestionGetsItsImage()
        {
            entwurf = new KiFrageEntwurf { Typ = QuestionType.Reveal, Fragetext = "Was ist das?", Aufloesung = "Der Eiffelturm", Bildsuche = "Eiffelturm", Aufdeckart = "Blur", Stufen = 5 };
            var vm = Editor();
            vm.Ki.Notizen = "Aufdeckfrage Eiffelturm, unscharf";

            await vm.Ki.VorbauenAsync();
            await vm.Ki.Bildlauf;

            Assert.AreNotEqual(string.Empty, ((RevealQuestion)vm.Question!).ImageFileName);
            Assert.IsTrue(vm.CanSave, string.Join("; ", vm.Issues.Select(i => i.Message)));
        }

        [TestMethod]
        public async Task ContentIsReplacedOnlyAfterAYes()
        {
            entwurf = Buzzer();
            UserPrompt.Current = rueckfrage = new RecordingUserPrompt(answer: false);
            var vm = Editor();
            vm.Fragetext = "Schon getippt";
            vm.Ki.Notizen = "Eiffelturm";

            await vm.Ki.VorbauenAsync();

            Assert.AreEqual(1, rueckfrage.Confirms.Count);
            Assert.AreEqual(0, anfragen.Count, "Ein Nein darf keinen Aufruf kosten.");
            Assert.AreEqual("Schon getippt", vm.Fragetext);
        }

        [TestMethod]
        public async Task ADraftNeverLandsOnAnotherQuestion()
        {
            var vm = Editor();
            var andere = Factory.CreateNewQuestion(QuestionType.Default);
            vm.Ki.Notizen = "Eiffelturm";
            vm.Ki.FrageKi = (_, _) =>
            {
                vm.Question = andere;
                return Task.FromResult(new KiEntwurfAntwort { Entwuerfe = [Buzzer()] });
            };

            await vm.Ki.VorbauenAsync();

            Assert.AreSame(andere, vm.Question);
            Assert.AreEqual(string.Empty, vm.Fragetext);
        }

        [TestMethod]
        public async Task APictureThatArrivesLateDoesNotLandOnTheNextQuestion()
        {
            entwurf = Buzzer();
            suche.Halt = new TaskCompletionSource();
            var vm = Editor();
            vm.Ki.Notizen = "Eiffelturm";
            await vm.Ki.VorbauenAsync();

            var naechste = Factory.CreateNewQuestion(QuestionType.Default);
            vm.Question = naechste;
            suche.Halt.SetResult();
            await vm.Ki.Bildlauf;

            Assert.AreEqual(string.Empty, naechste.Notes);
            Assert.IsFalse(vm.Zeileneditor!.Abschluss!.HatMedium);
            Assert.AreEqual(0, vm.Ki.Bilder.Stellen.Count);
        }

        [TestMethod]
        public async Task WithoutAnyKiTheAnswersThemselvesAreSearched()
        {
            var vm = Editor(QuestionType.MultipleChoice);
            vm.Zeileneditor!.Zeilen[0].Text = "Peru";
            vm.Zeileneditor.Zeilen[1].Text = "Kuba";
            vm.Zeileneditor.Zeilen[1].Schritt.ResourceFileName = "eigenes.png";
            vm.Zeileneditor.Zeilen[1].Schritt.ResourceTyp = ResourceType.Image;
            suche.Leer.Add("Peru");

            await vm.Ki.Bilder.ZeigeAsync(vm.Ki.Bilder.PlaetzeAusMaske());

            CollectionAssert.AreEqual(new[] { "Peru", "Kuba" }, suche.Worte);
            StringAssert.Contains(vm.Ki.Bilder.Stellen[0].Status, "Nichts gefunden");
            Assert.AreEqual("eigenes.png", vm.Zeileneditor.Zeilen[1].Schritt.ResourceFileName, "Ein eigenes Bild wird nur auf Klick ersetzt.");
        }

        [TestMethod]
        public async Task ADraftIsSavedAsANewQuestionWithItsPictures()
        {
            entwurf = Flaggen();
            entwurf.Kategorie = null;
            var vm = Editor();
            var kategorie = new Category { Id = Guid.NewGuid(), Designation = $"Kat-{Guid.NewGuid():N}" };
            using (var ctrl = new CategoriesController())
            {
                await ctrl.InsertAsync(kategorie);
                await ctrl.SaveChangesAsync();
            }

            vm.Categories = [kategorie];
            vm.SelectedCategory = kategorie;
            vm.Ki.Notizen = "Flaggen";
            await vm.Ki.VorbauenAsync();
            await vm.Ki.Bildlauf;
            await vm.VMSaveAsync();

            Assert.AreEqual(EditResultState.New, vm.ResultState, string.Join("; ", vm.Issues.Select(i => i.Message)));
            var id = vm.Question!.Id;

            try
            {
                using var ctrl = new QuestionBasesController();
                var geladen = (await ctrl.GetAsync(id))!;
                Assert.AreEqual(2, geladen.Steps.Count(s => s.ResourceTyp == ResourceType.Image && !s.IsFinish));
                Assert.IsTrue(geladen.KiUngeprueft);
                StringAssert.Contains(geladen.Notes, "Flagge Perus");
            }
            finally
            {
                using (var ctrl = new QuestionBasesController())
                {
                    await ctrl.DeleteAsync(id);
                    await ctrl.SaveChangesAsync();
                }

                using (var ctrl = new CategoriesController())
                {
                    await ctrl.DeleteAsync(kategorie.Id);
                    await ctrl.SaveChangesAsync();
                }
            }
        }
    }
}
