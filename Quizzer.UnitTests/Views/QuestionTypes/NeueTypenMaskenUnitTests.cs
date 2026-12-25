using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using Quizzer.Views.QuestionTypes;
using Quizzer.Views.QuestionTypes.Typed;
using Quizzer.DataModels.Questions.Schrittbau;
using SkiaSharp;
using System.IO;
using System.Windows;

namespace Quizzer.UnitTests.Views.QuestionTypes
{
    /// <summary>Die Masken aus M54: Begriffsliste, Lied und Bild mit Ziel.</summary>
    [TestClass]
    public class NeueTypenMaskenUnitTests
    {
        private const string Bild = "masken-probe.png";

        [TestCleanup]
        public void BildWeg()
        {
            // Den Ordner legt nur an, wer das Bild braucht - ohne ihn wirft File.Delete.
            var pfad = Path.Combine(Settings.ResourceRootFolder, Bild);
            if (File.Exists(pfad))
                File.Delete(pfad);
        }

        private static (EditQuestionViewModel Vm, TMaske Maske) Neu<TMaske>(QuestionType typ) where TMaske : ZeileneditorViewModel
        {
            var vm = ZeileneditorUnitTests.Mit(typ, f =>
            {
                f.DesignationShort = "N";
                f.CategoryId = Guid.NewGuid();
                f.QuestionText = "Probe?";
            });

            Assert.IsInstanceOfType<TMaske>(vm.Zeileneditor, $"{typ} bekommt nicht seine Maske.");
            Assert.AreSame(vm.Zeileneditor, vm.Zeileneditor!.Zusatzmaske, "Ohne Zusatzmaske bleibt die Maske leer.");

            return (vm, (TMaske)vm.Zeileneditor);
        }

        private static string Offen(EditQuestionViewModel vm) => string.Join(" | ", vm.Issues.Where(i => i.IsError).Select(i => i.Code));

        private static bool Waehle(StepZeile zeile, string datei, ResourceType art)
        {
            zeile.Schritt.ResourceFileName = datei;
            zeile.Schritt.ResourceTyp = art;
            return true;
        }

        [TestMethod]
        [DataRow(QuestionType.TopList, "Merkur\nVenus", "Merkur\nVenus\nErde")]
        [DataRow(QuestionType.FreeText, " \n", "Wien | Vienna")]
        public void TheListDecidesWhetherTheQuestionCanBeSaved(QuestionType typ, string zuWenig, string genug)
        {
            var (vm, maske) = Neu<BegriffslisteViewModel>(typ);

            maske.Liste = zuWenig;
            Assert.IsFalse(vm.CanSave, "Mit zu kurzer Liste speicherbar.");

            maske.Liste = genug;
            Assert.IsTrue(vm.CanSave, $"Nicht speicherbar. Offen: {Offen(vm)}");
            Assert.AreEqual(genug, vm.Question is TopListQuestion t ? t.Entries : ((FreeTextQuestion)vm.Question!).AcceptedAnswers);
        }

        /// <summary>Eine umgestellte Auswahlfrage wird zur Liste - in Hinweisen am Beamer verriete sie die Lösung.</summary>
        [TestMethod]
        public void SwitchingTheTypeMovesTheAnswersIntoTheList()
        {
            var (_, auswahl) = Neu<BegriffslisteViewModel>(QuestionType.TopList);
            auswahl.Liste = "Rom\nParis\nWien";

            var (_, freitext) = Neu<BegriffslisteViewModel>(QuestionType.FreeText);
            Assert.IsTrue(freitext.Uebernimm(auswahl));
            Assert.AreEqual("Rom\nParis\nWien", freitext.Liste);

            var mc = ZeileneditorUnitTests.Mit(QuestionType.MultipleChoice).Zeileneditor!;
            mc.Zeilen[0].Text = "Rom";
            mc.Zeilen[1].Text = "Wien";
            mc.Zeilen[1].IstRichtig = true;

            Assert.IsTrue(freitext.Uebernimm(mc));
            Assert.AreEqual("Wien", freitext.Liste, "Die falschen Antworten gelten jetzt als richtig.");
        }

        [TestMethod]
        public void OneFileBecomesThreeStagesOfTheSameSong()
        {
            var (vm, maske) = Neu<LiedViewModel>(QuestionType.Song);
            maske.Abschluss!.Text = "Alle meine Entchen";
            Assert.IsFalse(vm.CanSave, "Ohne Lied speicherbar.");

            maske.MediumWaehlen = z => Waehle(z, "lied.mp3", ResourceType.Audio);
            maske.WaehleCommand.Execute(null);

            Assert.IsTrue(vm.CanSave, $"Nicht speicherbar. Offen: {Offen(vm)}");
            CollectionAssert.AreEqual(new[] { 1000, 3000, 10000 }, maske.Zeilen.Select(z => z.Schritt.MediaEndMs).ToArray());

            maske.Probe.Ausschnitt.Von = "0:30";
            CollectionAssert.AreEqual(new[] { 31000, 33000, 40000 }, maske.Zeilen.Select(z => z.Schritt.MediaEndMs).ToArray(),
                "Der Anfang gilt nicht für alle Stufen.");

            var ids = maske.Zeilen.Select(z => z.Schritt.Id).ToList();
            maske.Laengen = "2 / 5";
            CollectionAssert.AreEqual(new[] { 32000, 35000 }, maske.Zeilen.Select(z => z.Schritt.MediaEndMs).ToArray());
            CollectionAssert.AreEqual(ids[..2], maske.Zeilen.Select(z => z.Schritt.Id).ToList(), "Die Schritte sind neue Zeilen in der Datenbank.");

            maske.Laengen = "bald";
            Assert.AreEqual(2, maske.Zeilen.Count, "Eine unlesbare Eingabe hat die Stufen verändert.");
            StringAssert.Contains(maske.Fehler, "nicht lesbar");
        }

        [TestMethod]
        public void AClickSetsTheTargetAndANewImageClearsIt()
        {
            SchreibeBild();
            var (vm, maske) = Neu<OrtViewModel>(QuestionType.Location);
            maske.SetzeZiel(new Bildpunkt(0.2, 0.3));
            Assert.IsNull(maske.Ziel, "Ohne Bild lässt sich ein Ziel setzen.");

            maske.MediumWaehlen = z => Waehle(z, Bild, ResourceType.Image);
            maske.WaehleCommand.Execute(null);
            Assert.IsNotNull(maske.Kartenbild);
            Assert.IsFalse(vm.CanSave, "Ohne Ziel speicherbar.");

            maske.SetzeZiel(new Bildpunkt(0.2, 0.3));
            Assert.AreEqual(0.3, ((LocationQuestion)vm.Question!).TargetY);
            Assert.IsTrue(vm.CanSave, $"Nicht speicherbar. Offen: {Offen(vm)}");

            maske.WaehleCommand.Execute(null);
            Assert.IsNull(maske.Ziel, "Das Ziel des alten Bildes gilt für das neue.");
        }

        /// <summary>Die Masken erscheinen wirklich im Editor: jede Vorlage baut auf und bekommt eine Fläche.</summary>
        [TestMethod]
        [DataRow(QuestionType.TopList, typeof(UcBegriffslisteView))]
        [DataRow(QuestionType.FreeText, typeof(UcBegriffslisteView))]
        [DataRow(QuestionType.Song, typeof(UcLiedView))]
        [DataRow(QuestionType.Location, typeof(UcOrtView))]
        public void TheMaskIsShownInTheEditor(QuestionType typ, Type ansicht)
        {
            var maske = ZeileneditorUnitTests.Mit(typ).Zeileneditor;

            UiTestHost.Run(() =>
            {
                var view = new ZeileneditorView { DataContext = maske };
                view.Measure(new Size(900, 900));
                view.Arrange(new Rect(0, 0, 900, 900));
                view.UpdateLayout();

                var gefunden = ZeileneditorUnitTests.Nachfahren<FrameworkElement>(view).SingleOrDefault(e => e.GetType() == ansicht);

                Assert.IsNotNull(gefunden, $"{typ}: die Maske fehlt im Editor.");
                Assert.IsTrue(gefunden.ActualHeight > 60, $"{typ}: die Maske hat keine Fläche ({gefunden.ActualHeight}).");
            });
        }

        private static void SchreibeBild()
        {
            using var bild = new SKBitmap(200, 100);
            bild.Erase(SKColors.SteelBlue);
            using var png = bild.Encode(SKEncodedImageFormat.Png, 90);

            Directory.CreateDirectory(Settings.ResourceRootFolder);
            File.WriteAllBytes(Path.Combine(Settings.ResourceRootFolder, Bild), png.ToArray());
        }
    }
}
