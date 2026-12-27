using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Transfer.Ki;
using Quizzer.Logic.Bilder;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Logic.Ki;
using Quizzer.Views.Spielaufbau;
using SkiaSharp;
using System.IO;
using System.Windows;

namespace Quizzer.UnitTests.Views.Spielaufbau
{
    /// <summary>„Spiel mit KI bauen" (M80) mit nachgestellter KI und Bildersuche: vom Thema bis zum angelegten Spiel.</summary>
    [TestClass]
    public class KiSpielUnitTests
    {
        /// <summary>Zu jedem Wort ein Bild. PNG und JPEG, denn beide gehen eigene Wege auf die Platte.</summary>
        private sealed class Sammlung : IBildersammlung
        {
            public TaskCompletionSource? Halt { get; set; }

            public async Task<IReadOnlyDictionary<string, Bildtreffer>> FindeAlleAsync(IReadOnlyCollection<string> worte, CancellationToken ct)
            {
                if (Halt != null)
                    await Halt.Task.WaitAsync(ct);

                return worte.ToDictionary(w => w, w => new Bildtreffer(
                    "commons.wikimedia.org", $"File:{w}.jpg", new Uri("https://upload.wikimedia.org/x.jpg"), "Anna", "CC0", "https://commons.wikimedia.org/wiki/x"));
            }

            public Task<Bilddaten> VorschauAsync(Bildtreffer treffer, CancellationToken ct)
            {
                var png = treffer.Datei.Contains('1');
                using var bild = new SKBitmap(320, 200);
                using var daten = SKImage.FromBitmap(bild).Encode(png ? SKEncodedImageFormat.Png : SKEncodedImageFormat.Jpeg, 90);
                return Task.FromResult(new Bilddaten(png ? "image/png" : "image/jpeg", daten.ToArray()));
            }
        }

        private readonly string marke = Guid.NewGuid().ToString("N")[..6];
        private readonly List<KiEntwurfAnfrage> anfragen = [];
        private readonly Sammlung sammlung = new();
        private Func<KiEntwurfAnfrage, Task<KiEntwurfAntwort>> antworte = null!;
        private KiSpielViewModel vm = null!;
        private string alterOrdner = null!;
        private string ordner = null!;

        [TestInitialize]
        public async Task SetUp()
        {
            alterOrdner = Settings.FilePathQuizzer;
            ordner = Path.Combine(Path.GetTempPath(), "quizzer-kispiel-" + marke);
            Settings.FilePathQuizzer = ordner;
            UserPrompt.Current = new RecordingUserPrompt(answer: true);
            antworte = a => Task.FromResult(Antwort(a));

            vm = new KiSpielViewModel();
            vm.Bau.FrageStatus = _ => Task.FromResult(new KiStatusDto(true, string.Empty, 20, false, "Probe-KI"));
            vm.Bau.FrageKi = (anfrage, _) =>
            {
                anfragen.Add(anfrage);
                return antworte(anfrage);
            };
            vm.Bau.Sammlung = sammlung;
            vm.Bau.Gleichzeitig = 1;
            await vm.LoadAsync();
            vm.Eingaben.Name = $"Abend-{marke}";
        }

        [TestCleanup]
        public async Task TearDown()
        {
            vm.Bau.Dispose();
            Settings.FilePathQuizzer = alterOrdner;
            UserPrompt.Reset();

            if (Directory.Exists(ordner))
                Directory.Delete(ordner, recursive: true);

            if (vm.Angelegt is { } spiel)
            {
                using var games = new GamesController();
                await games.DeleteAsync(spiel.Id);
                await games.SaveChangesAsync();
            }
        }

        private KiEntwurfAntwort Antwort(KiEntwurfAnfrage a) => new()
        {
            VerbleibendHeute = 20 - anfragen.Count,
            Entwuerfe = [.. a.Spielfeld!.Reihen.Select(r => Entwurf(a, r, anfragen.Count))],
        };

        /// <summary>Lauter verschiedene Buchstabenfolgen, sonst hielte die Ähnlichkeitsprüfung sie für dieselbe Frage.</summary>
        private static string Wort(string thema, int reihe, int lauf)
            => string.Concat(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes($"{thema}{reihe}{lauf}")))[..24].Select(z => (char)('a' + z % 23)));

        private static KiFrageEntwurf Entwurf(KiEntwurfAnfrage a, KiReihe r, int lauf) => new()
        {
            Reihe = r.Nummer, Typ = QuestionType.Default, Fragetext = $"{Wort(a.Thema, r.Nummer, lauf)}?", Bezeichnung = $"{a.Thema} {r.Nummer} L{lauf}",
            Punkte = 1, Aufloesung = $"Lösung {a.Thema} {r.Nummer}", Loesungsbild = $"Fund {r.Nummer}", Quellen = ["https://de.wikipedia.org/wiki/Quiz"],
            Zeilen = [new KiZeile { Text = "Hinweis" }],
        };

        private KiSpielkachel Kachel(int x, int y) => vm.Bau.Spalten[x].Kacheln[y];

        [TestMethod]
        public async Task ThemesAndRowsBecomeAStoredGameWithPictures()
        {
            vm.Eingaben.Themen = $"Filme{marke}: nur Klassiker\nBerge{marke}";
            vm.Eingaben.Reihen = 3;
            Assert.AreEqual("Filme|Berge", string.Join('|', vm.Bau.Spalten.Select(s => s.Thema.Replace(marke, string.Empty))));
            StringAssert.Contains(vm.Aufwand, "6 Fragen in 2 Aufrufen");
            StringAssert.Contains(vm.Aufwand, "20 frei");

            await vm.BuildAsync();

            Assert.AreEqual((6, 6), (vm.Bau.Fertig, vm.Bau.Gesamt), vm.Bau.Status);
            Assert.AreEqual($"Filme{marke}: nur Klassiker", anfragen[0].Thema);
            Assert.AreEqual("fertig · 1 Bild", Kachel(0, 1).Stand);
            Assert.IsNotNull(Kachel(0, 1).Vorschau, "Die Vorschau zeigt das geladene Bild nicht.");
            Assert.IsTrue(vm.HasUnsavedChanges);
            Assert.IsFalse(Directory.Exists(Settings.ResourceRootFolder), "Vor dem Anlegen landet nichts bei den Medien.");

            await vm.CreateAsync();

            Assert.IsFalse(vm.HasUnsavedChanges);
            using var games = new GamesController();
            var spiel = (await games.GetAsync(vm.Angelegt!.Id))!;
            Assert.AreEqual($"Abend-{marke}", spiel.Designation);
            CollectionAssert.AreEquivalent(new[] { 100, 200, 300, 100, 200, 300 }, spiel.SpielbareZellen.Select(z => z.CurrentPoints).ToList());

            using var fragen = new QuestionBasesController();
            var frage = (await fragen.GetAsync(spiel.SpielbareZellen.Single(z => z.X == 1 && z.Y == 1).QuestionBaseId!.Value))!;
            var bild = frage.Steps.Single(s => s.IsFinish).ResourceFileName;
            Assert.AreEqual(".jpg", Path.GetExtension(bild));
            Assert.IsTrue(File.Exists(Path.Combine(Settings.ResourceRootFolder, bild)), "Das Bild fehlt im Medienordner.");
            Assert.IsTrue(frage.KiUngeprueft && frage.Notes.Contains("wikipedia.org/wiki/Quiz") && frage.Notes.Contains("Anna"), frage.Notes);
        }

        [TestMethod]
        public async Task AnotherQuestionReplacesTheOldOneOnlyIfOneComes()
        {
            vm.Eingaben.Themen = "Filme\nBerge";
            vm.Eingaben.Reihen = 2;
            await vm.BuildAsync();
            var kachel = Kachel(1, 0);
            var vorher = kachel.Titel;

            await vm.Bau.RedraftAsync([kachel.Zelle]);
            Assert.AreNotEqual(vorher, kachel.Titel);
            Assert.AreEqual(1, anfragen[^1].Anzahl);
            CollectionAssert.Contains(anfragen[^1].Spielfeld!.Vorhanden, $"{vorher} (Lösung Berge 1)");

            var bleibt = kachel.Titel;
            antworte = _ => throw new KiFehler("Limit erreicht.");
            await vm.Bau.RedraftAsync([kachel.Zelle]);

            Assert.AreEqual(bleibt, kachel.Titel);
            Assert.AreEqual(4, vm.Bau.Fertig);
            StringAssert.Contains(vm.Bau.Status, "bleibt stehen");
        }

        [TestMethod]
        public async Task StoppingKeepsWhatIsThereAndTheRestCanBeFilledLater()
        {
            vm.Eingaben.Themen = "Filme\nBerge\nMusik";
            vm.Eingaben.Reihen = 2;
            var halt = new TaskCompletionSource<KiEntwurfAntwort>();
            antworte = a => a.Thema == "Berge" ? halt.Task : Task.FromResult(Antwort(a));

            var lauf = vm.BuildAsync();
            Assert.IsTrue(vm.Bau.Arbeitet && !vm.Bau.Bereit);
            Assert.AreEqual("KI schreibt …", Kachel(1, 0).Stand);
            Assert.IsFalse(vm.CreateCommand.CanExecute(null) || vm.BuildCommand.CanExecute(null));

            vm.CancelCommand.Execute(null);
            halt.SetCanceled();
            await lauf;

            Assert.AreEqual((2, "noch leer"), (vm.Bau.Fertig, Kachel(1, 0).Stand), vm.Bau.Status);
            StringAssert.StartsWith(vm.Bau.Status, "Abgebrochen");
            Assert.AreEqual("Fehlende füllen", vm.BauText);

            antworte = a => Task.FromResult(Antwort(a));
            var bisher = anfragen.Count;
            await vm.BuildAsync();
            Assert.AreEqual((6, 2), (vm.Bau.Fertig, anfragen.Count - bisher));
        }

        [TestMethod]
        public async Task PicturesCanBeSkippedWithoutLosingTheQuestions()
        {
            vm.Eingaben.Themen = "Filme";
            vm.Eingaben.Reihen = 2;
            sammlung.Halt = new TaskCompletionSource();

            var lauf = vm.BuildAsync();
            Assert.AreEqual("sucht Bilder …", Kachel(0, 0).Stand);
            Assert.IsTrue(vm.Bau.SkipPicturesCommand.CanExecute(null));

            vm.Bau.SkipPicturesCommand.Execute(null);
            await lauf;

            Assert.AreEqual((2, "fertig"), (vm.Bau.Fertig, Kachel(0, 0).Stand), vm.Bau.Status);
            Assert.IsFalse(vm.Bau.SkipPicturesCommand.CanExecute(null));
        }

        [TestMethod]
        public async Task SuggestedThemesJoinTheOnesAlreadyWritten()
        {
            KiHilfeAnfrage? gefragt = null;
            vm.FrageHilfe = (anfrage, _) =>
            {
                gefragt = anfrage;
                return Task.FromResult(new KiHilfeAntwort { VerbleibendHeute = 4, Themen = [new KiThema { Name = "Raumfahrt", Beschreibung = "Von Sputnik bis heute." }] });
            };
            vm.Eingaben.Themen = "Filme";
            vm.Eingaben.Wuensche = "Leute um die 40";

            await vm.SuggestThemesAsync();

            Assert.AreEqual((4, "Leute um die 40", "Filme"), (gefragt!.Anzahl, gefragt.Anweisung, gefragt.Stand));
            Assert.AreEqual("Filme|Raumfahrt", string.Join('|', vm.Bau.Spalten.Select(s => s.Thema)));
            StringAssert.Contains(vm.Aufwand, "4 frei");

            vm.FrageHilfe = (_, _) => throw new KiFehler("Gerade nicht.");
            await vm.SuggestThemesAsync();
            Assert.AreEqual(("Gerade nicht.", 2, false), (vm.Bau.Status, vm.Bau.Spalten.Count, vm.Bau.Arbeitet));
        }

        [TestMethod]
        public void WhatIsMissingInTheOrderIsSaidAndNothingCanBeStarted()
        {
            Assert.AreEqual(Visibility.Visible, vm.LeerVisibility);
            Assert.IsFalse(vm.BuildCommand.CanExecute(null));
            StringAssert.Contains(vm.Aufwand, "Thema");

            vm.Eingaben.Themen = "Filme";
            Assert.IsTrue(vm.BuildCommand.CanExecute(null));
            Assert.AreEqual((Visibility.Collapsed, 5), (vm.LeerVisibility, vm.Bau.Spalten.Single().Kacheln.Count));

            foreach (var typ in vm.Eingaben.Typen)
                typ.Gewaehlt = false;

            Assert.IsFalse(vm.BuildCommand.CanExecute(null));
            StringAssert.Contains(vm.Aufwand, "Fragetyp");
        }
    }
}
