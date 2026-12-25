using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels;
using Quizzer.DataModels.Themes;

namespace Quizzer.LogicUnitTests.DataModels.Themes
{
    /// <summary>
    /// Die Rückfall-Regel eines Designs: was der Design-Ordner nicht mitbringt, kommt aus dem
    /// Auslieferungsstand.
    /// <para>
    /// Daran hängt die Zusage, dass das bestehende Design bleibt. Fiele sie aus, sähe ein Spiel
    /// mit einem halb gefüllten Design schwarz aus statt wie bisher - und zwar erst auf dem
    /// Beamer, vor Gästen.
    /// </para>
    /// </summary>
    [TestClass]
    public class ThemeAssetsUnitTests
    {
        private string wurzel = null!;
        private string mitgeliefert = null!;
        private string vorher = null!;
        private string mitgeliefertVorher = null!;

        [TestInitialize]
        public void SetUp()
        {
            vorher = Settings.FilePathQuizzer;
            mitgeliefertVorher = Settings.GrunddesignRoot;

            var probe = Path.Combine(Path.GetTempPath(), "QuizzerThemeTest-" + Guid.NewGuid().ToString("N"));

            wurzel = Path.Combine(probe, "Daten");
            mitgeliefert = Path.Combine(probe, "Grunddesign");

            Directory.CreateDirectory(wurzel);

            Settings.FilePathQuizzer = wurzel;

            // Umgelenkt und leer: sonst hinge jede Zusicherung hier davon ab, ob neben dem
            // Testlauf zufaellig ein mitgeliefertes Design liegt.
            Settings.GrunddesignRoot = mitgeliefert;
        }

        [TestCleanup]
        public void TearDown()
        {
            Settings.FilePathQuizzer = vorher;
            Settings.GrunddesignRoot = mitgeliefertVorher;

            try
            {
                var probe = Path.GetDirectoryName(wurzel)!;

                if (Directory.Exists(probe))
                    Directory.Delete(probe, recursive: true);
            }
            catch
            {
                // Ein liegengebliebener Temp-Ordner ist kein Grund, einen Test rot zu faerben.
            }
        }

        private void LegeDateiAn(string relativerPfad)
        {
            var voll = Path.Combine(wurzel, relativerPfad);

            Directory.CreateDirectory(Path.GetDirectoryName(voll)!);
            File.WriteAllText(voll, "x");
        }

        /// <summary>Ohne Design kommt alles aus dem Datenverzeichnis.</summary>
        [TestMethod]
        public void WithoutAThemeEverythingComesFromTheShippedFolder()
        {
            foreach (var textur in ThemeAssets.Texturen)
            {
                Assert.AreEqual(Path.Combine(wurzel, textur.Dateiname),
                    ThemeAssets.Resolve(null, textur.Dateiname),
                    $"{textur.Beschriftung} wird nicht aus dem Auslieferungsstand geholt.");

                Assert.IsFalse(ThemeAssets.IsOwn(null, textur.Dateiname),
                    "Ohne Design kann keine Textur eigen sein.");
            }
        }

        /// <summary>Hinweise stehen auf dem Antwortfeld des Designs, solange es keine eigene Schrittleiste mitbringt.</summary>
        [TestMethod]
        public void HintsUseTheAnswerTileUntilTheThemeBringsItsOwnBar()
        {
            LegeDateiAn("HorizontalBackground.png");
            LegeDateiAn(Path.Combine("Themes", "Probe", "GridBackground.png"));

            var design = Path.Combine(wurzel, "Themes", "Probe");

            Assert.AreEqual(Path.Combine(wurzel, "GridBackground.png"), ThemeAssets.ResolveShown(null, "HorizontalBackground.png"));
            Assert.AreEqual(Path.Combine(design, "GridBackground.png"), ThemeAssets.ResolveShown("Probe", "HorizontalBackground.png"));

            LegeDateiAn(Path.Combine("Themes", "Probe", "HorizontalBackground.png"));

            Assert.AreEqual(Path.Combine(design, "HorizontalBackground.png"), ThemeAssets.ResolveShown("Probe", "HorizontalBackground.png"));
        }

        /// <summary>Was das Design mitbringt, gewinnt.</summary>
        [TestMethod]
        public void AnOwnTextureWins()
        {
            LegeDateiAn(Path.Combine("Themes", "Probe", "Background.png"));

            Assert.AreEqual(Path.Combine(wurzel, "Themes", "Probe", "Background.png"),
                ThemeAssets.Resolve("Probe", "Background.png"),
                "Die eigene Textur wurde nicht genommen.");

            Assert.IsTrue(ThemeAssets.IsOwn("Probe", "Background.png"));
        }

        /// <summary>
        /// Der Kern: was das Design <b>nicht</b> mitbringt, kommt weiter aus dem
        /// Auslieferungsstand. Ohne diese Zusicherung wäre ein unvollständiges Design nicht von
        /// einem vollständigen zu unterscheiden.
        /// </summary>
        [TestMethod]
        public void WhatTheThemeLacksStillComesFromTheShippedFolder()
        {
            LegeDateiAn(Path.Combine("Themes", "Probe", "Background.png"));
            LegeDateiAn("CellBackground.png");

            Assert.AreEqual(Path.Combine(wurzel, "CellBackground.png"),
                ThemeAssets.Resolve("Probe", "CellBackground.png"),
                "Eine fehlende Textur muss aus dem Auslieferungsstand kommen.");

            Assert.IsFalse(ThemeAssets.IsOwn("Probe", "CellBackground.png"),
                "Diese Textur bringt das Design nicht mit.");

            // Und die Gegenrichtung im selben Design, damit die Aussage nicht bloss
            // \"alles kommt aus der Wurzel\" lautet.
            Assert.IsTrue(ThemeAssets.IsOwn("Probe", "Background.png"));
        }

        /// <summary>
        /// Ein Design-Ordner, den es gar nicht gibt, ist kein Fehler - es bleibt beim
        /// Auslieferungsstand. Sonst risse ein von Hand gelöschter Ordner den Spielabend ab.
        /// </summary>
        [TestMethod]
        public void AMissingThemeFolderIsHarmless()
        {
            Assert.AreEqual(Path.Combine(wurzel, "Background.png"),
                ThemeAssets.Resolve("GibtEsNicht", "Background.png"));

            Assert.IsFalse(ThemeAssets.IsOwn("GibtEsNicht", "Background.png"));
        }

        /// <summary>
        /// M44: fehlt eine Grundtextur im Datenverzeichnis, kommt sie aus dem mitgelieferten
        /// Design - ohne Design am Spiel und ebenso für ein Design, das sie nicht mitbringt.
        /// </summary>
        [TestMethod]
        public void WhatTheDataFolderLacksComesFromTheShippedDesign()
        {
            var datei = Path.Combine(mitgeliefert, "CellBackground.png");

            Directory.CreateDirectory(mitgeliefert);
            File.WriteAllText(datei, "x");

            Assert.AreEqual(datei, Settings.CellBackgroundImagePath,
                "Die Grundtextur kommt nicht aus dem mitgelieferten Design.");

            Assert.AreEqual(datei, ThemeAssets.Resolve(null, "CellBackground.png"));

            Assert.AreEqual(datei, ThemeAssets.Resolve("Probe", "CellBackground.png"),
                "Ein Design ohne diese Textur muss sie ebenfalls mitgeliefert bekommen.");

            // Was auch dort nicht liegt, zeigt weiter ins Datenverzeichnis - dorthin gehoert es.
            Assert.AreEqual(Path.Combine(wurzel, "Background.png"), Settings.BackgroundImagePath);
        }

        /// <summary>
        /// Die Gegenrichtung: eine eigene Datei im Datenverzeichnis schlägt das mitgelieferte
        /// Design. Sonst verlöre ein bestehender Rechner mit eigenen Grundtexturen sein Aussehen.
        /// </summary>
        [TestMethod]
        public void AnOwnFileInTheDataFolderBeatsTheShippedDesign()
        {
            Directory.CreateDirectory(mitgeliefert);
            File.WriteAllText(Path.Combine(mitgeliefert, "CellBackground.png"), "x");
            LegeDateiAn("CellBackground.png");

            Assert.AreEqual(Path.Combine(wurzel, "CellBackground.png"), Settings.CellBackgroundImagePath,
                "Das mitgelieferte Design hat die eigene Grundtextur verdraengt.");

            Assert.AreEqual(Path.Combine(wurzel, "CellBackground.png"),
                ThemeAssets.Resolve(null, "CellBackground.png"));
        }

        /// <summary>
        /// Die Liste der Texturen ist vollständig und widerspruchsfrei - jeder Schlüssel und
        /// jeder Dateiname kommt genau einmal vor.
        /// </summary>
        [TestMethod]
        public void TheTextureListIsConsistent()
        {
            var texturen = ThemeAssets.Texturen;

            Assert.IsTrue(texturen.Count >= 10,
                $"Nur {texturen.Count} Texturen - dann fehlt etwas.");

            Assert.AreEqual(texturen.Count, texturen.Select(t => t.Schluessel).Distinct().Count(),
                "Zwei Texturen teilen sich einen Schluessel.");

            Assert.AreEqual(texturen.Count, texturen.Select(t => t.Dateiname).Distinct().Count(),
                "Zwei Texturen teilen sich einen Dateinamen - eine wuerde die andere ueberschreiben.");

            foreach (var t in texturen)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(t.Beschriftung),
                    $"{t.Schluessel} hat keine Beschriftung - die Zeile im Editor bliebe leer.");

                Assert.IsFalse(string.IsNullOrWhiteSpace(t.Erklaerung),
                    $"{t.Schluessel} sagt nicht, wo die Textur auftaucht.");

                StringAssert.EndsWith(t.Dateiname, ".png",
                    $"{t.Schluessel} zeigt nicht auf eine PNG-Datei.");
            }
        }

        /// <summary>
        /// AP9: der Dateiname einer Textur steht als Zeichenkette nur in <c>ThemeAssets.cs</c>. Bis 2026-12-25 stand er
        /// dreimal da - in der Liste, in <c>Settings</c> und im Konstruktor von <c>ThemeBrushes</c>; wer eine Datei
        /// umbenannte, musste alle drei treffen, und nichts sagte es ihm.
        /// </summary>
        [TestMethod]
        public void ATextureFileNameIsWrittenInOnePlaceOnly()
        {
            var wurzelRepo = new DirectoryInfo(AppContext.BaseDirectory);

            while (wurzelRepo != null && !File.Exists(Path.Combine(wurzelRepo.FullName, "Quizzer.slnx")))
                wurzelRepo = wurzelRepo.Parent;

            Assert.IsNotNull(wurzelRepo, "Quizzer.slnx nicht gefunden.");

            string[] projekte = ["Quizzer", "Quizzer.DataModels", "Quizzer.Logic", "Quizzer.Client", "Quizzer.Server", "LocalBuzzer.Service"];
            var trenner = Path.DirectorySeparatorChar;

            var fundstellen = projekte
                .SelectMany(p => Directory.EnumerateFiles(Path.Combine(wurzelRepo.FullName, p), "*.cs", SearchOption.AllDirectories))
                .Where(datei => !datei.Contains($"{trenner}obj{trenner}") && !datei.Contains($"{trenner}bin{trenner}"))
                .Where(datei => Path.GetFileName(datei) != "ThemeAssets.cs")
                .SelectMany(datei => File.ReadLines(datei)
                    .Where(zeile => !zeile.TrimStart().StartsWith("//"))
                    .SelectMany(zeile => ThemeAssets.Texturen.Where(t => zeile.Contains($"\"{t.Dateiname}\"")))
                    .Select(t => $"{Path.GetRelativePath(wurzelRepo.FullName, datei)}: \"{t.Dateiname}\""))
                .ToList();

            Assert.AreEqual(0, fundstellen.Count,
                "Dateinamen von Texturen ausserhalb von ThemeAssets.cs - dort die Konstante nehmen: " + string.Join("; ", fundstellen));
        }
    }
}
