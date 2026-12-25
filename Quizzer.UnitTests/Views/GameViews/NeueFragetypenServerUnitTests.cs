using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using Quizzer.TestShared;
using Quizzer.UnitTests.PlayThrough;
using Quizzer.Views.GameViews.QuestionViews;
using SkiaSharp;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using static Quizzer.Views.GameViews.Sub.PlayerResultContext;

namespace Quizzer.UnitTests.Views.GameViews
{
    /// <summary>Die Typen aus M54 im Fragefenster, mit echtem Server und Telefonen: „Top 10", „Wo ist das?" und „Freitext für alle".</summary>
    [TestClass]
    public class NeueFragetypenServerUnitTests : SonderregelServerTestBasis
    {
        private const string Bild = "geheimes-ziel-paris.png";

        protected override int Port => TestPorts.NeueTypen;

        [TestCleanup]
        public void BildWeg()
        {
            // Den Ordner legt nur an, wer das Bild braucht - ohne ihn wirft File.Delete.
            var pfad = Path.Combine(Settings.ResourceRootFolder, Bild);
            if (File.Exists(pfad))
                File.Delete(pfad);
        }

        private async Task TippeAsync(int telefon, string text) => await phones[telefon].InvokeAsync("SubmitInput", new { value = text });

        private Task<bool> IstDranAsync(int telefon)
            => WarteAsync(() => Stand(telefon) is { Layout: BuzzerControlsLayout.Input, CurrentLayoutLocked: false, ExcludedFromQuestion: false });

        /// <summary>Alles, was dieses Telefon je bekommen hat.</summary>
        private string AllesAn(int telefon)
        {
            lock (staende[telefon])
                return JsonSerializer.Serialize(staende[telefon]);
        }

        [TestMethod]
        public async Task TopTenGoesAroundUntilOneIsLeft()
        {
            FrageEinrichten = f => ((TopListQuestion)f).Entries = "Merkur\nVenus\nErde\nMars";
            var vm = await OeffneAsync(CellSpecialRule.None, spieler: 3, kontostaende: [300, 100, 200], typ: QuestionType.TopList);

            // --- Der Letzte beginnt, und nur er darf tippen ---
            Assert.IsTrue(await IstDranAsync(1), "Wer hinten liegt, beginnt nicht.");
            Assert.IsTrue(await WarteAsync(() => Stand(0)!.ExcludedFromQuestion && Stand(2)!.ExcludedFromQuestion), "Außer dem Ersten darf noch jemand tippen.");
            StringAssert.Contains(Stand(0)!.ExcludedReason, "Spieler 2 ist an der Reihe");

            await TippeAsync(1, "wenus");
            Assert.IsTrue(await IstDranAsync(2), "Nach einem Treffer geht es nicht reihum weiter.");
            Assert.AreEqual("Spieler 2", vm.Top10.Tafel[0][1].Von, "„Venus“ ist nicht aufgedeckt - trotz des kleinen Tippfehlers.");

            // --- Doppelt genannt: derselbe noch einmal ---
            var runde = Stand(2)!.ResetCount;
            await TippeAsync(2, "Venus");
            Assert.IsTrue(await WarteAsync(() => vm.Top10.Meldung.Contains("war schon dran") && Stand(2)!.ResetCount > runde), "Doppelt Genanntes gibt keinen zweiten Versuch.");

            await TippeAsync(2, "Mond");
            Assert.IsTrue(await IstDranAsync(0));
            StringAssert.Contains(vm.Top10.Teilnehmerzeile, "Ausgeschieden: Spieler 3");
            Assert.IsTrue(await WarteAsync(() => Stand(2)!.ExcludedReason?.StartsWith("Du bist ausgeschieden") == true), "Das Telefon sagt nicht, dass man draußen ist.");

            // --- Ohne Nennung geschlossen gilt als gepasst: Spieler 2 bleibt übrig ---
            await vm.Top10.DanebenCommand.ExecuteAsync(null);
            Assert.AreEqual("Gewonnen: Spieler 2", vm.Top10.Kopfzeile);
            Assert.AreEqual(ScoreSuggestion.Right, Karte(vm, 1).Suggestion);
            Assert.AreEqual(ScoreSuggestion.None, Karte(vm, 0).Suggestion, "Ausgeschieden ist nicht „falsch“.");
            Assert.AreEqual(1, vm.ShowResultWindowCalls);

            await vm.Top10.ZuruecknehmenCommand.ExecuteAsync(null);
            Assert.AreEqual(ScoreSuggestion.None, Karte(vm, 1).Suggestion, "Nach dem Zurücknehmen bleibt der Sieger vorgeschlagen.");
            Assert.IsTrue(await IstDranAsync(0), "Nach dem Zurücknehmen ist der Letzte nicht wieder dran.");

            // --- Die Liste bleibt am Laptop, auch aufgelöst ---
            for (var i = 0; i < 3; i++)
                Assert.IsFalse(AllesAn(i).Contains("Merkur") || AllesAn(i).Contains("Mars"), $"Telefon {i} hat die Liste bekommen: {AllesAn(i)}");

            await vm.ClosedForTestAsync();
            Assert.AreEqual(string.Empty, vm.Top10.Kopfzeile, "Nach der Frage steht der Ablauf noch.");
            TestEnvironment.ThrowIfAnythingWasSwallowed();
        }

        [TestMethod]
        public async Task TheNearestTapWinsAndThePhonesNeverSeeTheFileName()
        {
            SchreibeBild();
            FrageEinrichten = f =>
            {
                var ort = (LocationQuestion)f;
                ort.ImageFileName = Bild;
                ort.Ziel = new Bildpunkt(0.5, 0.5);
            };
            var vm = await OeffneAsync(CellSpecialRule.None, spieler: 3, typ: QuestionType.Location);

            Assert.IsTrue(await IstDranAsync(0));
            var bild = serverVm!.BuzzerControlsViewModel!.BuzzerController!.StateManager.BuzzerInputState.Bild;
            Assert.IsNotNull(bild, "Die Telefone haben kein Bild.");
            StringAssert.Contains(AllesAn(0), bild.Adresse);

            using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{Port}") };
            using (var antwort = await http.GetAsync(bild.Adresse))
            {
                Assert.AreEqual(HttpStatusCode.OK, antwort.StatusCode);
                Assert.AreEqual("image/png", antwort.Content.Headers.ContentType?.MediaType);
            }
            Assert.AreEqual(HttpStatusCode.NotFound, (await http.GetAsync($"/fragebild/{Guid.NewGuid():N}")).StatusCode);

            // Das Bild ist doppelt so breit wie hoch: 0,2 nach oben ist näher als 0,15 zur Seite.
            await TippeAsync(0, "0.6500;0.5000");
            await TippeAsync(1, "0.5000;0.3000");
            await TippeAsync(2, "Paris");
            await TippeAsync(2, "0.1000;0.1000");

            Assert.IsTrue(await WarteAsync(() => vm.Schaetzung.Ortstipps.Count == 3), "Nicht alle Punkte sind ausgewertet.");
            Assert.AreEqual(ScoreSuggestion.Right, Karte(vm, 1).Suggestion);
            Assert.AreEqual(ScoreSuggestion.None, Karte(vm, 0).Suggestion, "Gemessen wurde ohne die Form des Bildes.");
            Assert.AreEqual("Spieler 2", vm.Schaetzung.Ortstipps.Single(t => t.IstSieger).Name);

            for (var i = 0; i < 3; i++)
            {
                Assert.IsFalse(AllesAn(i).Contains("paris", StringComparison.OrdinalIgnoreCase), "Der Dateiname steht am Telefon.");
                Assert.IsFalse(AllesAn(i).Contains("target", StringComparison.OrdinalIgnoreCase), "Das Ziel steht am Telefon.");
            }

            await vm.ClosedForTestAsync();
            Assert.AreEqual(HttpStatusCode.NotFound, (await http.GetAsync(bild.Adresse)).StatusCode, "Nach der Frage ist das Bild noch abrufbar.");
            TestEnvironment.ThrowIfAnythingWasSwallowed();
        }

        [TestMethod]
        public async Task EveryMatchingAnswerIsSuggestedAndNobodyIsMarkedWrong()
        {
            FrageEinrichten = f => ((FreeTextQuestion)f).AcceptedAnswers = "Großglockner | Glockner";
            var vm = await OeffneAsync(CellSpecialRule.None, spieler: 3, typ: QuestionType.FreeText);

            Assert.IsTrue(await IstDranAsync(2));
            await TippeAsync(0, "grossglokner");
            await TippeAsync(1, "Zugspitze");
            await TippeAsync(2, "Glockner");

            Assert.IsTrue(await WarteAsync(() => Karte(vm, 0).Suggestion == ScoreSuggestion.Right && Karte(vm, 2).Suggestion == ScoreSuggestion.Right),
                "Ein kleiner Tippfehler oder die zweite Schreibweise wird nicht vorgeschlagen.");
            Assert.AreEqual(ScoreSuggestion.None, Karte(vm, 1).Suggestion, "Eine unpassende Antwort ist ungefragt falsch gewertet.");
            StringAssert.Contains(vm.Schaetzung.AppreciateSummary, "Passt: Spieler 1, Spieler 3");
            Assert.IsFalse(AllesAn(1).Contains("glockner", StringComparison.OrdinalIgnoreCase), "Die Lösung steht am Telefon.");
            TestEnvironment.ThrowIfAnythingWasSwallowed();
        }

        /// <summary>Der Beamer nennt bei Top 10 und Freitext nie vorab, was gesucht ist - und bei Lied nicht den Dateinamen.</summary>
        [TestMethod]
        public async Task TheBoardHidesWhatNobodyHasNamed()
        {
            FrageEinrichten = f => ((TopListQuestion)f).Entries = "Merkur\nVenus\nErde";
            var vm = await OeffneAsync(CellSpecialRule.None, spieler: 2, typ: QuestionType.TopList);

            Assert.IsTrue(vm.Top10.Tafel.SelectMany(s => s).All(z => z.Name.Length == 0), "Die Tafel zeigt einen Platz, den niemand genannt hat.");
            CollectionAssert.AreEqual(new[] { "Merkur", "Venus", "Erde" }, vm.Top10.Loesung.Select(z => z.Name).ToArray());

            await vm.Top10.GeltenLassenCommand.ExecuteAsync(vm.Top10.Loesung[2]);

            Assert.AreEqual("Erde", vm.Top10.Tafel[0][2].Name, "Von Hand geltend gemacht und trotzdem verdeckt.");
            Assert.IsFalse(vm.Top10.GeltenLassenCommand.CanExecute(vm.Top10.Loesung[2]), "Ein offener Platz lässt sich noch einmal aufdecken.");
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
