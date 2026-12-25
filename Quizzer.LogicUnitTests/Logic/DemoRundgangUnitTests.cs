using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Minispiele;
using Quizzer.DataModels.Questions.Sonderregeln;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Logic.Demo;

namespace Quizzer.LogicUnitTests.Logic
{
    /// <summary>
    /// Der Rundgang „Alles einmal" (M69): jeder Fragetyp, jede Minispiel-Art und jede Sonderregel außerhalb des Teamspiels, dazu
    /// Bild, Ton und Video - spielbar ohne Rückfrage beim Start, geleitet von dem, der ihn anlegt.
    /// </summary>
    [TestClass]
    public class DemoRundgangUnitTests
    {
        private string datenordnerVorher = string.Empty;

        [TestInitialize]
        public void SetUp()
        {
            TestDatabase.ClearDiscardedChanges();
            datenordnerVorher = Settings.FilePathQuizzer;
        }

        [TestCleanup]
        public async Task TearDown()
        {
            Settings.FilePathQuizzer = datenordnerVorher;
            await DemoDataRemover.RemoveAsync();
            TestDatabase.ClearDiscardedChanges();
        }

        /// <summary>Das Spiel samt Zellen und je Zelle die Frage mit Schritten, wie Editor und Spielstart sie laden.</summary>
        private static async Task<(Game Spiel, List<(GameGridCoordinate Zelle, QuestionBase Frage)> Zellen)> LadeAsync(Guid spielId)
        {
            using var spiele = new GamesController();
            using var fragen = new QuestionBasesController();

            var spiel = (await spiele.GetAsync(spielId))!;
            var zellen = new List<(GameGridCoordinate, QuestionBase)>();

            foreach (var zelle in spiel.GameGridCoordinates)
            {
                Assert.IsTrue(zelle.HatFrage, $"Zelle {zelle.X + 1}/{zelle.Y + 1} ist leer.");
                zellen.Add((zelle, (await fragen.GetAsync(zelle.QuestionBaseId!.Value))!));
            }

            return (spiel, zellen);
        }

        private static async Task<(Game Spiel, List<(GameGridCoordinate Zelle, QuestionBase Frage)> Zellen)> AnlegenAsync()
        {
            var ergebnis = await DemoRundgang.CreateAsync();
            Assert.IsNotNull(ergebnis, "Der Testordner war nicht beschreibbar - dann sagt die Probe nichts.");

            var geladen = await LadeAsync(ergebnis.Spiel.Id);
            Assert.AreEqual(ergebnis.Fragen, geladen.Zellen.Count, "Nicht jede Frage hat eine Zelle.");

            return geladen;
        }

        /// <summary>
        /// Über die Aufzählungen, nicht über eine abgeschriebene Liste. Eine Regel zählt nur, wo sie auch gespielt wird; was es nur
        /// im Teamspiel gibt, steht im Teamabend (<see cref="TeamabendUnitTests"/>).
        /// </summary>
        [TestMethod]
        public async Task EveryTypeEveryMinigameAndEverySpecialRuleIsInTheOneGame()
        {
            var (_, zellen) = await AnlegenAsync();

            var typen = zellen.Select(z => z.Frage.Typ).ToHashSet();
            var arten = zellen.Select(z => z.Frage).OfType<MinigameQuestion>().Select(m => m.Kind).ToHashSet();
            var regeln = zellen.Where(z => SpecialRuleProfiles.Applies(z.Zelle, z.Frage, false)).Select(z => z.Zelle.SpecialRule).ToHashSet();

            var fehlend = QuestionTypeProfiles.All.Where(p => !typen.Contains(p.Typ)).Select(p => p.DisplayName)
                .Concat(MinigameProfiles.All.Where(p => p.TeamScoring != MinispielTeamwertung.NurImTeamspiel && !arten.Contains(p.Kind)).Select(p => p.Kind.ToString()))
                .Concat(Enum.GetValues<CellSpecialRule>()
                    .Where(r => r != CellSpecialRule.None && !regeln.Contains(r) && SpecialRuleProfiles.TryFor(r, out var profil) && profil.PasstZu(false))
                    .Select(r => r.ToString()))
                .ToList();

            Assert.AreEqual(0, fehlend.Count, "Ohne Zelle: " + string.Join(", ", fehlend));
        }

        /// <summary>Weder Fehler noch Warnung: beides hielte den Spielstart mit einer Rückfrage an.</summary>
        [TestMethod]
        public async Task TheGameStartsWithoutAnyComplaint()
        {
            var (spiel, zellen) = await AnlegenAsync();
            var spielerzahl = spiel.Players.Count();
            var maengel = new List<string>();

            foreach (var (zelle, frage) in zellen)
            {
                var befunde = QuestionValidator.Validate(frage).ToList();

                if (frage is MinigameQuestion minispiel)
                    befunde.AddRange(MinigameChecks.ForPlayers(minispiel, spielerzahl));

                if (Sonderregelraster.Startbefund(zelle, frage, spiel.IsTeamGame) is { } regel)
                    befunde.Add(regel);

                maengel.AddRange(befunde.Select(b => $"{frage.Designation}: {b.Severity} {b.Message}"));
            }

            maengel.AddRange(Sonderregelraster.Spielbefunde(spiel.GameGridCoordinates).Select(b => b.Message));

            Assert.AreEqual(0, maengel.Count, string.Join(Environment.NewLine, maengel));
            Assert.IsTrue(zellen.All(z => z.Zelle.CurrentPoints > 0), "Eine Zelle ist null Punkte wert.");
        }

        /// <summary>In beiden Demospielen: jede Medienart kommt vor, und jede Datei liegt mit dem Inhalt da, den ihre Endung verspricht.</summary>
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task PictureSoundAndVideoArePresentAndReadable(bool teamabend)
        {
            // Ein eigener, leerer Ordner: sonst läge die Datei vielleicht noch von einem anderen Test da.
            Settings.FilePathQuizzer = Path.Combine(Path.GetTempPath(), $"quizzer-demo-{Guid.NewGuid():N}");

            try
            {
                var (_, zellen) = teamabend
                    ? await LadeAsync((await DemoDataSeeder.CreateTeamabendAsync()).Spiel.Id)
                    : await AnlegenAsync();

                var schritte = zellen.SelectMany(z => z.Frage.Steps).Where(s => s.ResourceTyp != ResourceType.None).ToList();

                foreach (var (art, endung, stelle, kennung) in new[]
                {
                    (ResourceType.Image, ".png", 1, "PNG"),
                    (ResourceType.Audio, ".wav", 0, "RIFF"),
                    (ResourceType.Video, ".mp4", 4, "ftyp"),
                })
                {
                    var dateien = schritte.Where(s => s.ResourceTyp == art).Select(s => s.ResourceFileName).Distinct().ToList();
                    Assert.AreNotEqual(0, dateien.Count, $"Keine Frage mit {art}.");

                    foreach (var datei in dateien)
                    {
                        Assert.AreEqual(endung, Path.GetExtension(datei));

                        var inhalt = File.ReadAllBytes(Path.Combine(Settings.ResourceRootFolder, datei));
                        Assert.AreEqual(kennung, System.Text.Encoding.ASCII.GetString(inhalt, stelle, kennung.Length), $"{datei} ist nicht lesbar.");
                    }
                }
            }
            finally
            {
                if (Directory.Exists(Settings.FilePathQuizzer))
                    Directory.Delete(Settings.FilePathQuizzer, recursive: true);
            }
        }

        /// <summary>
        /// Wer anlegt, leitet beide Spiele und besitzt die Fragen; ein überzähliger Demo-Moderator entsteht nicht. Er heißt hier
        /// wie eine Demo-Person - die Teams finden trotzdem die richtige.
        /// </summary>
        [TestMethod]
        public async Task TheOneWhoCreatesTheGamesLeadsThem()
        {
            var ich = new Player { Id = Guid.NewGuid(), Designation = "Rundgang-Leitung", DisplayName = "Anna" };

            using var spieler = new PlayersController();
            await spieler.InsertAsync(ich);
            await spieler.SaveChangesAsync();

            try
            {
                foreach (var id in new[] { (await DemoRundgang.CreateAsync(ich.Id))!.Spiel.Id, (await DemoDataSeeder.CreateTeamabendAsync(ich.Id)).Spiel.Id })
                {
                    var (spiel, zellen) = await LadeAsync(id);

                    Assert.AreEqual(ich.Id, spiel.ModeratorPlayerId, $"{spiel.Designation} leitet jemand anderes.");
                    Assert.IsFalse(spiel.PlayerXGames.Any(x => x.PlayerId == ich.Id), "Wer leitet, sitzt nicht am Spiel.");
                    Assert.IsTrue(zellen.All(z => z.Frage.OwnerPlayerId == ich.Id), "Eine Frage gehört jemand anderem.");
                }

                using var danach = new PlayersController();
                Assert.IsFalse((await danach.GetAllAsync()).Any(p => p.Designation == $"{DemoDataSeeder.Marke} Moderator"), "Ein Demo-Moderator ist entstanden.");
            }
            finally
            {
                await DemoDataRemover.RemoveAsync();
                await spieler.DeleteAsync(ich.Id);
                await spieler.SaveChangesAsync();
            }
        }

        /// <summary>Lassen sich die Medien nicht schreiben, entsteht gar nichts - kein halbes Spiel.</summary>
        [TestMethod]
        public async Task WithoutAWritableFolderNothingIsCreated()
        {
            var datei = Path.GetTempFileName();

            try
            {
                // Ein Ordner unter einer Datei lässt sich nirgends anlegen.
                Settings.FilePathQuizzer = datei;

                Assert.IsNull(await DemoRundgang.CreateAsync());

                using var spiele = new GamesController();
                Assert.IsFalse((await spiele.GetAllAsync()).Any(g => g.Designation.StartsWith(DemoDataSeeder.Marke, StringComparison.Ordinal)));
            }
            finally
            {
                File.Delete(datei);
            }
        }
    }
}
