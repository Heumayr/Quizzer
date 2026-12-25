using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Logic.Demo;
using Quizzer.Logic.Transfer;
using Quizzer.LogicUnitTests.Shared;

namespace Quizzer.LogicUnitTests.Logic
{
    /// <summary>
    /// Export und Import eines Spiels, von Ende zu Ende gegen die Datenbank.
    /// <para>
    /// <b>Nutzerwunsch vom 2026-09-06.</b> Der Import läuft mit dem angemeldeten Spielleiter, die
    /// Mitspieler werden dabei gewählt (oder keine), und Fragen werden <b>immer neu angelegt</b>
    /// (Entscheidung F09).
    /// </para>
    /// <para>
    /// Als Vorlage dient der Demo-Quizabend: er ist der einzige Bestand, der alle vier Fragetypen,
    /// Medien und ein volles Raster in einem Stück mitbringt.
    /// </para>
    /// </summary>
    [TestClass]
    public class GameExportImportUnitTests
    {
        private string arbeitsordner = string.Empty;
        private string datenVorher = string.Empty;
        private readonly FileSystemMediaVault tresor = new();

        [TestInitialize]
        public void SetUp()
        {
            TestDatabase.ClearDiscardedChanges();

            datenVorher = Settings.FilePathQuizzer;

            arbeitsordner = Path.Combine(Path.GetTempPath(), "quizzer-buendel-" + Guid.NewGuid());
            Directory.CreateDirectory(arbeitsordner);

            Settings.FilePathQuizzer = arbeitsordner;
        }

        [TestCleanup]
        public async Task TearDown()
        {
            await DemoDataRemover.RemoveAsync();

            await AufraeumenAsync();

            Settings.FilePathQuizzer = datenVorher;

            if (Directory.Exists(arbeitsordner))
                Directory.Delete(arbeitsordner, recursive: true);

            TestDatabase.ClearDiscardedChanges();
        }

        /// <summary>Räumt weg, was der Import angelegt hat - er trägt die Demo-Marke nicht.</summary>
        private static async Task AufraeumenAsync()
        {
            using var ctrlSpiele = new GamesController();

            foreach (var spiel in (await ctrlSpiele.GetAllAsync())
                     .Where(g => g.Designation.Contains("[Demo]", StringComparison.Ordinal)))
            {
                await ctrlSpiele.DeleteAsync(spiel.Id);
            }

            await ctrlSpiele.SaveChangesAsync();

            using var ctrlFragen = new QuestionBasesController();

            foreach (var frage in (await ctrlFragen.GetAllAsync())
                     .Where(f => f.Designation.Contains("[Demo]", StringComparison.Ordinal)))
            {
                await ctrlFragen.DeleteAsync(frage.Id);
            }

            await ctrlFragen.SaveChangesAsync();

            using var ctrlKategorien = new CategoriesController();

            foreach (var k in (await ctrlKategorien.GetAllAsync())
                     .Where(k => k.Designation.Contains("[Demo]", StringComparison.Ordinal)))
            {
                await ctrlKategorien.DeleteAsync(k.Id);
            }

            await ctrlKategorien.SaveChangesAsync();

            using var ctrlSpieler = new PlayersController();

            foreach (var p in (await ctrlSpieler.GetAllAsync())
                     .Where(p => p.Designation.Contains("[Demo]", StringComparison.Ordinal)))
            {
                await ctrlSpieler.DeleteAsync(p.Id);
            }

            await ctrlSpieler.SaveChangesAsync();
        }

        private async Task<(Guid SpielId, string Datei)> ExportiereDemoAsync()
        {
            var demo = await DemoDataSeeder.CreateAsync();

            var datei = Path.Combine(arbeitsordner, "probe" + GameExporter.Extension);

            await GameExporter.ExportAsync(demo.Spiel.Id, datei, tresor);

            return (demo.Spiel.Id, datei);
        }

        /// <summary>AP18: gezählt werden Abfragen, die Schritte lesen - vorher eine je Frage des Spiels.</summary>
        [TestMethod]
        public async Task AllQuestionsAreReadInOneQuery()
        {
            var demo = await DemoDataSeeder.CreateAsync();

            using var sql = new SqlMitschrift();
            var ergebnis = await GameExporter.ExportAsync(demo.Spiel.Id, Path.Combine(arbeitsordner, "eine" + GameExporter.Extension), tresor);

            Assert.IsTrue(ergebnis.Fragen > 1, "Mit einer Frage prüft das nichts.");
            Assert.AreEqual(1, sql.Reads("QuestionStepResource").Count);
        }

        /// <summary>
        /// <b>Die eigenen Texturen eines Designs kommen beim Import wirklich an.</b>
        /// <para>
        /// <b>Gemessen 2026-09-07:</b> der Export legte sie ordentlich ins Bündel, der Import
        /// schrieb sie als verwaiste <c>&lt;Prüfwert&gt;.png</c> zu den <b>Fragenmedien</b> - im
        /// Design-Ordner landete nichts. Das importierte Spiel sah damit aus wie der
        /// Auslieferungsstand, und bis zu zwölf Dateien blieben als Leichen liegen. Auf
        /// demselben Rechner fällt das nicht auf, weil dort das gleichnamige Design gefunden und
        /// wiederverwendet wird - der naheliegende Selbsttest deckt es also gerade nicht auf.
        /// </para>
        /// </summary>
        [TestMethod]
        public async Task TheOwnTexturesOfADesignSurviveTheRoundTrip()
        {
            var design = await DemoDataSeeder.CreateThemeAsync();

            Assert.IsNotNull(design, "Das Demo-Design wurde nicht angelegt.");

            // Eine eigene Textur in den Design-Ordner legen - so, wie es der Design-Editor tut.
            var inhalt = new byte[] { 9, 8, 7, 6, 5 };
            var texturname = Quizzer.DataModels.Themes.ThemeAssets.Texturen[0].Dateiname;

            Assert.IsTrue(tresor.WriteTextur(design!.FolderName, texturname, inhalt),
                "Die Probetextur liess sich nicht ablegen - dann misst dieser Test nichts.");

            var (_, datei) = await ExportiereDemoMitDesignAsync(design.Id);

            // Auf dem "anderen Rechner": Spiel, Design und Ordner weg. Erst das Spiel - der
            // Fremdschluessel Game.GameThemeId steht auf NO ACTION, ein Design unter einem
            // laufenden Spiel laesst sich nicht loeschen. demo-entfernen nimmt beides mit.
            await DemoDataRemover.RemoveAsync();

            var designOrdner = Path.Combine(arbeitsordner, "Themes", design.FolderName);

            if (Directory.Exists(designOrdner))
                Directory.Delete(designOrdner, recursive: true);

            var moderator = await LegeModeratorAnAsync();

            await GameImporter.ImportAsync(datei, tresor, moderator, [moderator]);

            using var ctrlDesigns = new GameThemesController();

            var neu = (await ctrlDesigns.GetAllAsync())
                .FirstOrDefault(d => d.Designation == design.Designation);

            Assert.IsNotNull(neu, "Das Design wurde beim Import nicht angelegt.");

            var abgelegt = tresor.Read(MediaRoot.Theme, neu!.FolderName, texturname);

            Assert.IsNotNull(abgelegt,
                "Die eigene Textur liegt nicht im Design-Ordner - das importierte Spiel sieht "
                + "aus wie der Auslieferungsstand.");

            CollectionAssert.AreEqual(inhalt, abgelegt,
                "Im Design-Ordner liegt etwas anderes als die exportierte Textur.");
        }

        /// <summary>
        /// <b>Die Gegenrichtung.</b> Das Bündel bestimmt den Dateinamen <b>nicht</b> - zugelassen
        /// sind ausschließlich die bekannten Texturnamen. Sonst könnte eine fremde Datei
        /// jeden Namen im Design-Ordner belegen.
        /// </summary>
        [TestMethod]
        public void OnlyKnownTextureNamesAreWritten()
        {
            Assert.IsFalse(tresor.WriteTextur("Probe", "boeswillig.png", [1, 2, 3]),
                "Ein beliebiger Dateiname wird angenommen - ein Buendel koennte damit jeden "
                + "Namen im Design-Ordner belegen.");

            Assert.IsFalse(tresor.WriteTextur("Probe", "..\entwischt.png", [1, 2, 3]),
                "Ein Pfad nach oben wird angenommen.");

            Assert.IsTrue(
                tresor.WriteTextur("Probe", Quizzer.DataModels.Themes.ThemeAssets.Texturen[0].Dateiname, [1, 2, 3]),
                "Eine bekannte Textur wird abgewiesen - dann kommt gar keine mehr an.");
        }

        /// <summary>Legt einen Spielleiter fuer den Import an.</summary>
        private static async Task<Guid> LegeModeratorAnAsync()
        {
            var id = Guid.NewGuid();

            using var ctrl = new PlayersController();

            await ctrl.InsertAsync(new Player
            {
                Id = id,
                Designation = "[Demo] Importeur",
                DisplayName = "Importeur",
            });

            await ctrl.SaveChangesAsync();

            return id;
        }

        /// <summary>Exportiert das Demospiel, nachdem ihm das Design zugewiesen wurde.</summary>
        private async Task<(Guid SpielId, string Datei)> ExportiereDemoMitDesignAsync(Guid designId)
        {
            var demo = await DemoDataSeeder.CreateAsync();

            using (var ctrl = new GamesController())
            {
                var spiel = await ctrl.GetAsync(demo.Spiel.Id);

                spiel!.GameThemeId = designId;

                await ctrl.UpdateAsync(spiel);
                await ctrl.SaveChangesAsync();
            }

            var datei = Path.Combine(arbeitsordner, "mitdesign" + GameExporter.Extension);

            await GameExporter.ExportAsync(demo.Spiel.Id, datei, tresor);

            return (demo.Spiel.Id, datei);
        }

        /// <summary>
        /// Der Durchstich: exportieren, importieren, und das Ergebnis steht wirklich in der
        /// Datenbank - mit Punkten, Schritten und dem angemeldeten Spielleiter.
        /// </summary>
        [TestMethod]
        public async Task AnExportedGameComesBackCompletely()
        {
            var (_, datei) = await ExportiereDemoAsync();

            Assert.IsTrue(File.Exists(datei), "Es wurde keine Datei geschrieben.");

            var moderator = Guid.NewGuid();

            using (var ctrlSpieler = new PlayersController())
            {
                await ctrlSpieler.InsertAsync(new Player
                {
                    Id = moderator,
                    Designation = "[Demo] Importeur",
                    DisplayName = "Importeur",
                });

                await ctrlSpieler.SaveChangesAsync();
            }

            var ergebnis = await GameImporter.ImportAsync(datei, tresor, moderator, [moderator]);

            Assert.AreEqual(12, ergebnis.Fragen, "Es kamen nicht alle zwoelf Fragen an.");

            using var ctrlSpiele = new GamesController();

            var importiert = await ctrlSpiele.GetAsync(ergebnis.Spiel.Id);

            Assert.IsNotNull(importiert, "Das importierte Spiel liess sich nicht laden.");

            Assert.AreEqual(moderator, importiert!.ModeratorPlayerId,
                "Der Spielleiter ist nicht der angemeldete - das Spiel liesse sich gar nicht starten.");

            Assert.AreEqual(1, importiert.PlayerXGames.Count,
                "Der gewaehlte Mitspieler wurde nicht eingetragen.");

            Assert.AreEqual(12, importiert.GameGridCoordinates.Count(c => c.QuestionBaseId.HasValue),
                "Nicht jede Zelle traegt wieder eine Frage.");

            var ohnePunkte = importiert.GameGridCoordinates
                .Where(c => c.QuestionBaseId.HasValue && c.CurrentPoints == 0)
                .ToList();

            Assert.AreEqual(0, ohnePunkte.Count,
                $"{ohnePunkte.Count} belegte Zellen haben null Punkte. Die Punkte sind gespeicherte "
                + "Spalten - ohne den Rechenaufruf nach dem Setzen von Spiel und Frage bleiben sie leer.");

            // Die Schritte, direkt gegen die Datenbank - nicht ueber ein ViewModel, das
            // Fehlendes stillschweigend nachlegt.
            using var ctrlFragen = new QuestionBasesController();

            foreach (var id in importiert.GameGridCoordinates
                         .Where(c => c.QuestionBaseId.HasValue)
                         .Select(c => c.QuestionBaseId!.Value))
            {
                var frage = await ctrlFragen.GetAsync(id);

                Assert.IsTrue(frage!.Steps.Count > 0,
                    $"Die Frage '{frage.Designation}' kam ohne Schritte an - das Spiel waere leer.");

                Assert.AreEqual(moderator, frage.OwnerPlayerId,
                    "Die importierte Frage gehoert nicht dem Importeur - sie waere fuer ihn unsichtbar.");
            }
        }

        /// <summary>
        /// M37 T1: ein Teamspiel kommt mit Einstellungen und Teams zurück - Name, Farbe, Reihenfolge, neue Ids, ohne
        /// Mitglieder und mit dem Sprecher am Anfang. Gegen die Datenbank, weil der Importeur die Teams selbst anlegt.
        /// R1-5: im Quellspiel sitzt ein Mitspieler bei Rot und wird mit importiert - nur so fiele eine mitgereiste
        /// Zuteilung auf.
        /// </summary>
        [TestMethod]
        public async Task ATeamGameComesBackWithItsTeamsButWithoutMembers()
        {
            var demo = await DemoDataSeeder.CreateAsync();
            var rot = new GameTeam { Id = Guid.NewGuid(), GameId = demo.Spiel.Id, Name = "Rot", ColorIndex = 5, SortOrder = 1, SpeakerTurn = 4 };
            var blau = new GameTeam { Id = Guid.NewGuid(), GameId = demo.Spiel.Id, Name = "Blau", ColorIndex = 4, SortOrder = 0 };
            var mitglied = await LegeModeratorAnAsync();

            using (var ctrl = new GamesController())
            using (var ctrlTeams = new GameTeamsController(ctrl))
            using (var ctrlPlaetze = new PlayerXGamesController(ctrl))
            {
                var spiel = await ctrl.GetAsync(demo.Spiel.Id);
                spiel!.IsTeamGame = true;
                spiel.TeamMinigameScoring = TeamMinigameScoring.Sum;
                spiel.TeamCouncilSeconds = 45;
                await ctrl.UpdateAsync(spiel);
                await ctrlTeams.InsertAsync(rot);
                await ctrlTeams.InsertAsync(blau);
                await ctrlPlaetze.InsertAsync(new PlayerXGame { Id = Guid.NewGuid(), GameId = demo.Spiel.Id, PlayerId = mitglied, GameTeamId = rot.Id });
                await ctrl.SaveChangesAsync();
            }

            var datei = Path.Combine(arbeitsordner, "teams" + GameExporter.Extension);
            await GameExporter.ExportAsync(demo.Spiel.Id, datei, tresor);
            var moderator = await LegeModeratorAnAsync();

            var ergebnis = await GameImporter.ImportAsync(datei, tresor, moderator, [moderator, mitglied]);

            using var ctrlSpiele = new GamesController();
            var importiert = (await ctrlSpiele.GetAsync(ergebnis.Spiel.Id))!;

            Assert.AreEqual((true, TeamMinigameScoring.Sum, 45),
                (importiert.IsTeamGame, importiert.TeamMinigameScoring, importiert.TeamCouncilSeconds));
            CollectionAssert.AreEqual(new[] { ("Blau", 4, 0, 0), ("Rot", 5, 1, 0) },
                importiert.GameTeams.OrderBy(t => t.SortOrder).Select(t => (t.Name, t.ColorIndex, t.SortOrder, t.SpeakerTurn)).ToList());
            Assert.IsFalse(importiert.GameTeams.Any(t => t.Id == rot.Id || t.Id == blau.Id), "Ein Team kam mit seiner alten Id an.");
            Assert.IsTrue(importiert.PlayerXGames.Any(x => x.PlayerId == mitglied), "Der im Quellspiel zugeteilte Mitspieler kam nicht mit - dann misst die Zeile darunter nichts.");
            Assert.IsTrue(importiert.PlayerXGames.All(x => x.GameTeamId == null), "Ein Mitspieler kam schon zugeteilt an.");
        }

        /// <summary>
        /// Zweimal importieren legt <b>neben</b> den Bestand, nicht darüber - und die Kategorien
        /// wachsen dabei nicht mit.
        /// <para>
        /// <b>Nutzerentscheidung F09.</b> Eine doppelte Frage ist ein Klick; eine überschriebene
        /// wäre der Verlust eigener Arbeit, denn der Schreibweg löscht jeden Schritt, der nicht
        /// im Bündel steht.
        /// </para>
        /// </summary>
        [TestMethod]
        public async Task ImportingTwiceAddsInsteadOfOverwriting()
        {
            var (_, datei) = await ExportiereDemoAsync();

            var ersteZahlen = await ZaehleAsync();

            var erster = await GameImporter.ImportAsync(datei, tresor, null, []);
            var zweiter = await GameImporter.ImportAsync(datei, tresor, null, []);

            Assert.AreNotEqual(erster.Spiel.Id, zweiter.Spiel.Id,
                "Der zweite Import hat das Spiel des ersten ueberschrieben.");

            var danach = await ZaehleAsync();

            Assert.AreEqual(ersteZahlen.Spiele + 2, danach.Spiele, "Es fehlt ein Spiel.");
            Assert.AreEqual(ersteZahlen.Fragen + 24, danach.Fragen,
                "Die Fragen wurden nicht zweimal angelegt - dann hat der zweite Import den "
                + "ersten ueberschrieben, und dabei geht jeder Schritt verloren, der nicht im "
                + "Buendel steht.");

            Assert.AreEqual(ersteZahlen.Kategorien, danach.Kategorien,
                "Die Kategorien haben sich vermehrt. Sie sollen zusammengefuehrt werden - sie "
                + "tragen ausser ihrer Bezeichnung nichts.");

            Assert.AreEqual(0, zweiter.NeueKategorien,
                "Der zweite Import meldet neue Kategorien, obwohl es dieselben sind.");
        }

        private static async Task<(int Spiele, int Fragen, int Kategorien)> ZaehleAsync()
        {
            using var ctrlSpiele = new GamesController();
            using var ctrlFragen = new QuestionBasesController();
            using var ctrlKategorien = new CategoriesController();

            return (
                (await ctrlSpiele.GetAllAsync()).Length,
                (await ctrlFragen.GetAllAsync()).Length,
                (await ctrlKategorien.GetAllAsync()).Length);
        }

        /// <summary>
        /// Ein Bündel, das gar keines ist, wird abgewiesen - mit einem Satz, der sagt warum.
        /// </summary>
        /// <summary>
        /// Sicherheitspruefung 2026-10-21: ein Design aus dem Buendel bekommt nie einen Ordner, den
        /// es schon gibt - "Standard " landet unter Windows sonst in "Standard".
        /// </summary>
        [TestMethod]
        public void AnImportedThemeNeverReusesAnExistingFolder()
        {
            Assert.AreEqual("Standard (2)", GameImporter.FreierOrdnerName("Standard", ["standard"]));
            Assert.AreEqual("Standard (3)", GameImporter.FreierOrdnerName("Standard", ["Standard", "Standard (2)"]));
            Assert.AreEqual("Abend", GameImporter.FreierOrdnerName("Abend", ["Standard"]));
        }

        /// <summary>Eine Entpackbombe bricht den Import ab, statt den Speicher zu fuellen.</summary>
        [TestMethod]
        public async Task AnOversizedBundleEntryIsRefused()
        {
            var datei = Path.Combine(arbeitsordner, "bombe" + GameExporter.Extension);

            using (var zip = System.IO.Compression.ZipFile.Open(datei, System.IO.Compression.ZipArchiveMode.Create))
            {
                var eintrag = zip.CreateEntry(Quizzer.DataModels.Transfer.GameExportSerializer.DocumentEntryName, System.IO.Compression.CompressionLevel.SmallestSize);

                await using var s = eintrag.Open();
                var nullen = new byte[1024 * 1024];

                // 25 MB Nullen - gepackt winzig, entpackt ueber der Grenze von 20 MB.
                for (var i = 0; i < 25; i++)
                    await s.WriteAsync(nullen);
            }

            Assert.IsTrue(new FileInfo(datei).Length < 1024 * 1024, "Die Probe ist keine Bombe.");

            await Assert.ThrowsExactlyAsync<InvalidDataException>(
                () => GameImporter.ImportAsync(datei, tresor, null, []),
                "Das uebergrosse Dokument wurde entpackt.");
        }

        [TestMethod]
        public async Task AFileThatIsNoBundleIsRejected()
        {
            var datei = Path.Combine(arbeitsordner, "kein-buendel" + GameExporter.Extension);

            await File.WriteAllTextAsync(datei, "das ist einfach nur Text");

            await Assert.ThrowsExactlyAsync<InvalidDataException>(
                () => GameImporter.ImportAsync(datei, tresor, null, []),
                "Eine Datei, die kein Buendel ist, wurde angenommen.");
        }
    }
}
