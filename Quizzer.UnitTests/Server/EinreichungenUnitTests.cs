using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.Client;
using Quizzer.DataModels;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Transfer.Einreichung;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.DataModels.Transfer.Server;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Server;
using Quizzer.Server.Einreichungen;
using SkiaSharp;
using System.IO;
using System.Net;
using System.Net.Http;

namespace Quizzer.UnitTests.Server
{
    /// <summary>
    /// Das Fenster „Einreichungen" (M51, Nr. 14) gegen einen Ersatzserver und die Testdatenbank: in den Katalog
    /// kommt nur, was freigegeben wurde - und genau einmal.
    /// </summary>
    [TestClass]
    public class EinreichungenUnitTests
    {
        private readonly List<Guid> fragen = new();
        private Guid kategorie;
        private Action<string> kopiereVorher = null!;
        private string? kopiert;

        [TestInitialize]
        public async Task SetUp()
        {
            kopiereVorher = EinreichungenViewModel.Kopiere;
            EinreichungenViewModel.Kopiere = text => kopiert = text;
            UserPrompt.Current = new RecordingUserPrompt(answer: true);
            UserSettings.SaveEinreichAdresse(null);

            using var ctrl = new CategoriesController();
            kategorie = (await ctrl.UpsertAsync(new Category { Id = Guid.NewGuid(), Designation = "Einreichprobe" })).Entity.Id;
            await ctrl.SaveChangesAsync();
        }

        [TestCleanup]
        public async Task TearDown()
        {
            EinreichungenViewModel.Kopiere = kopiereVorher;
            ServerSession.UseApiForTests(null);
            UserSettings.SaveEinreichAdresse(null);
            UserPrompt.Reset();

            using (var ctrl = new QuestionBasesController())
            {
                foreach (var id in fragen)
                    if (await ctrl.GetAsync(id) != null)
                        await ctrl.DeleteAsync(id);
                await ctrl.SaveChangesAsync();
            }

            using var kategorien = new CategoriesController();
            await kategorien.DeleteAsync(kategorie);
            await kategorien.SaveChangesAsync();
        }

        private EinreichungDto Einreichung(bool mitBild = false)
        {
            var id = Guid.NewGuid();
            fragen.Add(id);
            return new EinreichungDto
            {
                Id = id,
                LinkId = Guid.NewGuid(),
                LinkName = "Silvesterquiz",
                Von = "Mia",
                EingereichtAm = DateTimeOffset.Now,
                BildTyp = mitBild ? "image/png" : null,
                Entwurf = new KiFrageEntwurf
                {
                    Typ = QuestionType.Default,
                    Fragetext = "Wie heißt der höchste Berg Österreichs?",
                    Aufloesung = "Großglockner",
                    Schwierigkeit = 2,
                    BildIndex = mitBild ? 0 : null,
                },
            };
        }

        /// <summary>Der Server, wie ihn das Fenster sieht; <paramref name="loeschen"/> beantwortet das Wegräumen.</summary>
        private static async Task<ErsatzServer> ServerAsync(HttpStatusCode loeschen, byte[]? bild, params EinreichungDto[] offen)
        {
            var server = new ErsatzServer((pfad, _) => pfad switch
            {
                "/api/v1/auth/login" => ErsatzServer.Json(HttpStatusCode.OK, new TokenResponse(
                    "zugang", DateTimeOffset.UtcNow.AddMinutes(15), "erneuern", DateTimeOffset.UtcNow.AddDays(14),
                    new AccountInfo(Guid.NewGuid(), "anna", AccountRole.Member, Guid.NewGuid(), "Anna", false))),
                "/api/v1/einreichungen" => ErsatzServer.Json(HttpStatusCode.OK, new EinreichungenUebersicht([], [.. offen])),
                "/api/v1/einreichungen/links" => ErsatzServer.Json(HttpStatusCode.OK,
                    new EinreichLinkDto(Guid.NewGuid(), "Silvesterquiz", "abc123", DateTimeOffset.Now, DateTimeOffset.Now.AddDays(30), 0)),
                _ when pfad.EndsWith("/bild") => bild == null
                    ? new HttpResponseMessage(HttpStatusCode.NotFound)
                    : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bild) },
                _ => new HttpResponseMessage(loeschen),
            });

            var api = new QuizzerApiClient(new Uri("https://quizzer.example.org/api/v1/"), new MemoryTokenStore(), handler: server);
            await api.LoginAsync("anna", "Kennwort-123456");
            server.Anfragen.Clear();
            ServerSession.UseApiForTests(api);
            return server;
        }

        private async Task<EinreichungenViewModel> FensterAsync()
        {
            var vm = new EinreichungenViewModel();
            await vm.LoadForTestAsync();
            await vm.BildGeladen;
            vm.Kategorie = vm.Kategorien.Single(k => k.Id == kategorie);
            return vm;
        }

        private static async Task<int> AnzahlAsync(Guid id)
        {
            using var ctrl = new QuestionBasesController();
            return (await ctrl.GetAllAsync()).Count(f => f.Id == id);
        }

        [TestMethod]
        public async Task ApprovingPutsTheQuestionWithItsPictureIntoTheCatalogue()
        {
            var einreichung = Einreichung(mitBild: true);
            var server = await ServerAsync(HttpStatusCode.NoContent, Bild(40, 20), einreichung);
            var vm = await FensterAsync();
            Assert.IsNotNull(vm.Bild, vm.Message);
            Assert.AreEqual(Difficulty.Level2, vm.Schwierigkeit);
            Assert.AreEqual(0, await AnzahlAsync(einreichung.Id), "Schon vor der Freigabe im Katalog.");

            vm.Punkte = 300;
            await ((AsyncRelayCommand)vm.FreigebenCommand).ExecuteAsync(null);

            using var ctrl = new QuestionBasesController();
            var frage = await ctrl.GetAsync(einreichung.Id);
            Assert.IsNotNull(frage, vm.Message);
            Assert.AreEqual(300, frage.Points);
            Assert.AreEqual(kategorie, frage.CategoryId);
            StringAssert.Contains(frage.Notes, "Mia");

            var datei = frage.Steps.Select(s => s.ResourceFileName).Single(n => !string.IsNullOrEmpty(n));
            Assert.IsTrue(File.Exists(Path.Combine(Settings.ResourceRootFolder, datei!)), "Das Bild fehlt im Ressourcenordner.");
            Assert.IsTrue(server.Anfragen.Any(a => a.Pfad == $"/api/v1/einreichungen/{einreichung.Id}"), "Am Server nicht weggeräumt.");
            Assert.AreEqual(0, vm.Einreichungen.Count);
        }

        [TestMethod]
        public async Task ApprovingAgainAfterAFailedCleanupAddsNoSecondQuestion()
        {
            var einreichung = Einreichung();
            await ServerAsync(HttpStatusCode.InternalServerError, null, einreichung);
            var vm = await FensterAsync();

            await ((AsyncRelayCommand)vm.FreigebenCommand).ExecuteAsync(null);
            Assert.AreEqual(1, vm.Einreichungen.Count, "Die Zeile verschwand, obwohl der Server sie noch hat.");
            StringAssert.Contains(vm.Message, "nicht entfernt");

            await ServerAsync(HttpStatusCode.NoContent, null, einreichung);
            await ((AsyncRelayCommand)vm.FreigebenCommand).ExecuteAsync(null);

            Assert.AreEqual(1, await AnzahlAsync(einreichung.Id));
            Assert.AreEqual(0, vm.Einreichungen.Count);
        }

        [TestMethod]
        public async Task RejectingAsksFirstAndSavesNothing()
        {
            var einreichung = Einreichung();
            var server = await ServerAsync(HttpStatusCode.NoContent, null, einreichung);
            var vm = await FensterAsync();

            UserPrompt.Current = new RecordingUserPrompt(answer: false);
            await ((AsyncRelayCommand)vm.AblehnenCommand).ExecuteAsync(null);
            Assert.AreEqual(1, vm.Einreichungen.Count);
            Assert.AreEqual(1, server.Anfragen.Count, "Trotz Nein ging etwas an den Server.");

            UserPrompt.Current = new RecordingUserPrompt(answer: true);
            await ((AsyncRelayCommand)vm.AblehnenCommand).ExecuteAsync(null);
            Assert.AreEqual(0, vm.Einreichungen.Count);
            Assert.AreEqual(0, await AnzahlAsync(einreichung.Id));
        }

        [TestMethod]
        public async Task ANewLinkIsCopiedWithTheOutsideAddress()
        {
            var server = await ServerAsync(HttpStatusCode.NoContent, null);
            var vm = await FensterAsync();
            Assert.AreEqual("https://quizzer.example.org", vm.Adresse);

            vm.Adresse = "https://127.0.0.1:8543";
            await ((AsyncRelayCommand)vm.NeuerLinkCommand).ExecuteAsync(null);
            Assert.IsNull(kopiert, "Ein Link auf diesen Rechner hilft keinem Freund.");
            Assert.IsFalse(server.Anfragen.Any(a => a.Pfad.EndsWith("/links")));

            vm.Adresse = "https://quiz.example.at/";
            await ((AsyncRelayCommand)vm.NeuerLinkCommand).ExecuteAsync(null);
            Assert.AreEqual("https://quiz.example.at/einreichen/abc123", kopiert);
            Assert.AreEqual("https://quiz.example.at/", UserSettings.Load().EinreichAdresse);
        }

        private static byte[] Bild(int breite, int hoehe)
        {
            using var bitmap = new SKBitmap(breite, hoehe);
            bitmap.Erase(SKColors.Blue);
            using var bild = SKImage.FromBitmap(bitmap);
            return bild.Encode(SKEncodedImageFormat.Png, 100).ToArray();
        }

        [TestMethod]
        public void PicturesAreScaledDownAndRubbishIsRefused()
        {
            using var klein = SKBitmap.Decode(Einreichungsbild.Aufbereiten(Bild(3000, 1500)));
            Assert.AreEqual((Einreichungsbild.MaxKante, Einreichungsbild.MaxKante / 2), (klein.Width, klein.Height));

            Assert.IsNull(Einreichungsbild.Aufbereiten([0x89, 0x50, 0x4E, 0x47, 1, 2, 3]));
        }

        /// <summary>
        /// Handyfotos liegen oft quer und tragen die Lage nur als Vermerk (EXIF). Das Bild ist links rot und
        /// rechts blau; je Vermerk steht fest, wo Rot aufrecht landen muss.
        /// </summary>
        [TestMethod]
        [DataRow(1, false, 5, 20)]
        [DataRow(2, false, 75, 20)]
        [DataRow(3, false, 75, 20)]
        [DataRow(4, false, 5, 20)]
        [DataRow(5, true, 20, 5)]
        [DataRow(6, true, 20, 5)]
        [DataRow(7, true, 20, 75)]
        [DataRow(8, true, 20, 75)]
        public void APhonePictureComesOutUpright(int lage, bool hochkant, int rotX, int rotY)
        {
            using var fertig = SKBitmap.Decode(Einreichungsbild.Aufbereiten(FotoMitLage((byte)lage)));

            Assert.AreEqual(hochkant ? (40, 80) : (80, 40), (fertig.Width, fertig.Height));
            var rot = fertig.GetPixel(rotX, rotY);
            var blau = fertig.GetPixel(fertig.Width - 1 - rotX, fertig.Height - 1 - rotY);
            Assert.IsTrue(rot.Red > 200 && rot.Blue < 60, $"Rot steht nicht bei {rotX},{rotY}: {rot}");
            Assert.IsTrue(blau.Blue > 200 && blau.Red < 60, $"Blau steht nicht gegenüber: {blau}");
        }

        private static byte[] FotoMitLage(byte lage)
        {
            using var bitmap = new SKBitmap(80, 40);
            bitmap.Erase(SKColors.Blue);
            using (var canvas = new SKCanvas(bitmap))
            using (var rot = new SKPaint { Color = SKColors.Red })
                canvas.DrawRect(0, 0, 40, 40, rot);

            using var bild = SKImage.FromBitmap(bitmap);
            var jpeg = bild.Encode(SKEncodedImageFormat.Jpeg, 95).ToArray();

            // Ein EXIF-Abschnitt mit genau einem Eintrag: Orientation (0x0112), direkt hinter dem JPEG-Anfang.
            byte[] exif =
            [
                0xFF, 0xE1, 0x00, 0x22, (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0, 0,
                (byte)'M', (byte)'M', 0, 42, 0, 0, 0, 8,
                0, 1, 0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, lage, 0, 0, 0, 0, 0, 0,
            ];
            return [.. jpeg[..2], .. exif, .. jpeg[2..]];
        }
    }
}
