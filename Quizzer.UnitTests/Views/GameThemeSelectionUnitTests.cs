using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.Base;
using Quizzer.Base.Beamer;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Themes;
using Quizzer.ViewModels;
using Quizzer.Views;
using Quizzer.Views.GameViews.Sub;
using Quizzer.Views.StaticRessources;
using System.IO;
using System.Windows.Media;

namespace Quizzer.UnitTests.Views
{
    /// <summary>
    /// Wirkt die Designwahl bis dorthin, wo man sie sieht?
    /// <para>
    /// Der Weg ist lang: eine Zeile in <c>GameTheme</c>, ein Ordner auf der Platte, ein Pinsel
    /// im Zwischenspeicher, eine Property am Zell-ViewModel. Reißt er an einer Stelle, bleibt
    /// alles beim Alten - und zwar <b>lautlos</b>, weil der Auslieferungsstand der Rückfall ist.
    /// Ein Design, das nichts ändert, sähe genauso aus wie ein Design, das gar nicht ankommt.
    /// </para>
    /// </summary>
    [TestClass]
    public class GameThemeSelectionUnitTests
    {
        private string wurzel = null!;
        private string vorher = null!;

        [TestInitialize]
        public void SetUp()
        {
            vorher = Quizzer.DataModels.Settings.FilePathQuizzer;

            wurzel = Path.Combine(Path.GetTempPath(), "QuizzerThemeUi-" + Guid.NewGuid().ToString("N"));

            Directory.CreateDirectory(Path.Combine(wurzel, "Themes", "Probe"));

            Quizzer.DataModels.Settings.FilePathQuizzer = wurzel;

            ThemeBrushes.Forget();
        }

        [TestCleanup]
        public void TearDown()
        {
            Quizzer.DataModels.Settings.FilePathQuizzer = vorher;

            ThemeBrushes.Forget();

            try
            {
                if (Directory.Exists(wurzel))
                    Directory.Delete(wurzel, recursive: true);
            }
            catch
            {
                // Ein liegengebliebener Temp-Ordner faerbt keinen Test rot.
            }
        }

        /// <summary>Schreibt ein winziges, gueltiges PNG an die genannte Stelle.</summary>
        private void LegeBildAn(string relativerPfad)
        {
            // Ein 1x1-PNG. Es geht nur darum, dass WPF es laden kann - der Inhalt ist gleich.
            var png = Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

            var voll = Path.Combine(wurzel, relativerPfad);

            Directory.CreateDirectory(Path.GetDirectoryName(voll)!);
            File.WriteAllBytes(voll, png);
        }

        private static GameGridCoordinateViewModel BaueZelle()
        {
            var frage = new DefaultQuestion
            {
                Id = Guid.NewGuid(),
                Designation = "Probe",
                DesignationShort = "P",
                Points = 100,
                Difficulty = Difficulty.Level1,
            };

            var spiel = new Game { Id = Guid.NewGuid(), Designation = "Probe", Phase = 1 };

            var zelle = new GameGridCoordinate
            {
                Id = Guid.NewGuid(),
                GameId = spiel.Id,
                Game = spiel,
                Phase = 1,
                QuestionBaseId = frage.Id,
                QuestionBase = frage,
            };

            zelle.CalculateAndSetCurrentPoints();

            return new GameGridCoordinateViewModel(zelle);
        }

        /// <summary>
        /// Ohne Design zeichnet die Zelle mit dem Auslieferungsstand - Bezugspunkt fuer alles
        /// Weitere.
        /// </summary>
        [TestMethod]
        public void WithoutAThemeTheCellUsesTheShippedBrush()
        {
            ThemeBrushes.SetCurrent(null);

            var zelle = BaueZelle();

            Assert.AreSame(ThemeBrushes.Standard.Zelle, zelle.IsDoneBrush,
                "Ohne Design muss der mitgelieferte Pinsel kommen.");
        }

        /// <summary>
        /// Das Wappen eines Teams kommt aus dem Design, je Teamfarbe eines; die übrigen bleiben beim mitgelieferten.
        /// </summary>
        [TestMethod]
        public void AThemeWithItsOwnCrestChangesOnlyThatTeam()
        {
            LegeBildAn(Path.Combine("Themes", "Probe", ThemeAssets.Teamwappen[5].Dateiname));
            ThemeBrushes.SetCurrent(new GameTheme { Id = Guid.NewGuid(), Designation = "Probe", FolderName = "Probe" });

            var spiel = new Game { Id = Guid.NewGuid(), IsTeamGame = true };
            var rot = new TeamKachel(spiel, new GameTeam { Id = Guid.NewGuid(), Name = "Rot", ColorIndex = 5 }, []);
            var blau = new TeamKachel(spiel, new GameTeam { Id = Guid.NewGuid(), Name = "Blau", ColorIndex = 4 }, []);

            Assert.IsInstanceOfType<ImageBrush>(rot.Wappen, "Das eigene Wappen kommt nicht an.");
            Assert.AreNotSame(ThemeBrushes.Standard.Teamwappen[5], rot.Wappen, "Rot trägt weiter das mitgelieferte Wappen.");
            Assert.AreSame(ThemeBrushes.Standard.Teamwappen[4], blau.Wappen, "Blau hat sein mitgeliefertes Wappen verloren.");
            Assert.IsNull(new TeamKachel(spiel, null, []).Wappen, "„Ohne Team\" trägt das Wappen eines Teams.");
        }

        /// <summary>
        /// Der Kern: bringt das Design eine eigene Zelltextur mit, zeichnet die Zelle damit -
        /// und zwar mit einem <b>anderen</b> Pinsel als ohne Design.
        /// </summary>
        [TestMethod]
        public void AThemeWithItsOwnTextureChangesTheCellBrush()
        {
            LegeBildAn(Path.Combine("Themes", "Probe", "CellBackground.png"));

            var design = new GameTheme
            {
                Id = Guid.NewGuid(),
                Designation = "Probe",
                FolderName = "Probe",
            };

            Assert.IsTrue(ThemeAssets.IsOwn("Probe", "CellBackground.png"),
                "Das Testbild liegt nicht dort, wo es liegen muss - dann misst der Rest nichts.");

            Assert.IsTrue(ThemeBrushes.SetCurrent(design),
                "Die Umstellung meldet keine Aenderung.");

            var zelle = BaueZelle();

            Assert.AreNotSame(ThemeBrushes.Standard.Zelle, zelle.IsDoneBrush,
                "Die Zelle zeichnet weiter mit dem mitgelieferten Pinsel - die Designwahl "
                + "kommt nicht an.");

            Assert.IsInstanceOfType<ImageBrush>(zelle.IsDoneBrush,
                "Die eigene Textur wurde nicht als Bildpinsel geladen.");
        }

        /// <summary>
        /// Die Gegenrichtung, und die wichtigere: was das Design <b>nicht</b> mitbringt, bleibt
        /// beim Auslieferungsstand. Genau das ist die Zusage "das bestehende Design bleibt".
        /// </summary>
        [TestMethod]
        public void WhatTheThemeLacksKeepsTheShippedBrush()
        {
            LegeBildAn(Path.Combine("Themes", "Probe", "CellBackground.png"));

            var design = new GameTheme
            {
                Id = Guid.NewGuid(),
                Designation = "Probe",
                FolderName = "Probe",
            };

            ThemeBrushes.SetCurrent(design);

            // Die Zelltextur ist eigen, der Hintergrund nicht.
            Assert.AreNotSame(ThemeBrushes.Standard.Zelle, ThemeBrushes.Current.Zelle,
                "Die eigene Zelltextur kam nicht an.");

            Assert.AreSame(ThemeBrushes.Standard.Hintergrund, ThemeBrushes.Current.Hintergrund,
                "Der Hintergrund wurde ersetzt, obwohl das Design keinen mitbringt.");

            Assert.AreSame(ThemeBrushes.Standard.SpaltenKopf, ThemeBrushes.Current.SpaltenKopf,
                "Der Spaltenkopf wurde ersetzt, obwohl das Design keinen mitbringt.");
        }

        /// <summary>
        /// Zurueck auf kein Design heisst zurueck auf den Auslieferungsstand. Ohne diese Probe
        /// waere nicht auszuschliessen, dass ein einmal gesetztes Design haengen bleibt.
        /// </summary>
        [TestMethod]
        public void SwitchingBackRestoresTheShippedDesign()
        {
            LegeBildAn(Path.Combine("Themes", "Probe", "CellBackground.png"));

            ThemeBrushes.SetCurrent(new GameTheme { Id = Guid.NewGuid(), FolderName = "Probe" });

            Assert.AreNotSame(ThemeBrushes.Standard.Zelle, ThemeBrushes.Current.Zelle);

            Assert.IsTrue(ThemeBrushes.SetCurrent(null), "Die Rueckkehr meldet keine Aenderung.");

            Assert.AreSame(ThemeBrushes.Standard.Zelle, ThemeBrushes.Current.Zelle,
                "Nach der Rueckkehr zeichnet das Programm nicht wieder mit dem "
                + "Auslieferungsstand.");
        }

        /// <summary>
        /// Der Animationsstil wechselt auch zwischen Designs, die sich die Pinsel teilen (ohne Ordner), und nach dem Speichern
        /// eines schon geladenen Designs - der Zwischenspeicher der Pinsel haengt nur am Ordner.
        /// </summary>
        [TestMethod]
        [DataRow("")]
        [DataRow("Probe")]
        public void TheAnimationSchemeFollowsTheDesignEvenWhenTheBrushesStay(string ordner)
        {
            ThemeBrushes.SetCurrent(new GameTheme { FolderName = ordner, AnimationScheme = AnimationScheme.DarkFantasy });
            Assert.AreEqual(AnimationScheme.DarkFantasy, Bewegung.Schema);

            Assert.IsFalse(ThemeBrushes.SetCurrent(new GameTheme { FolderName = ordner, AnimationScheme = AnimationScheme.Neon }),
                "Dieselben Pinsel melden eine Aenderung.");
            Assert.AreEqual(AnimationScheme.Neon, Bewegung.Schema);

            ThemeBrushes.SetCurrent(null);
            Assert.AreEqual(GameTheme.ShippedAnimationScheme, Bewegung.Schema, "Ohne Design bleibt der Stil des letzten haengen.");
        }

        /// <summary>
        /// AP8: eine Zahl, die dieser Stand nicht kennt, bekommt ueberall den Auslieferungsstand. Bis 2026-12-25 lief der
        /// Beamer dann als Party und das Telefon als Dark Fantasy.
        /// </summary>
        [TestMethod]
        public void AnUnknownAnimationSchemeFallsBackToTheShippedOneEverywhere()
        {
            const AnimationScheme unbekannt = (AnimationScheme)99;
            Assert.IsFalse(Enum.IsDefined(unbekannt));

            Assert.AreSame(Bewegungsablauf.Zu(GameTheme.ShippedAnimationScheme), Bewegungsablauf.Zu(unbekannt), "Auftritte");
            Assert.AreSame(Schrittablauf.Zu(GameTheme.ShippedAnimationScheme), Schrittablauf.Zu(unbekannt), "Schrittwechsel");
            Assert.AreEqual(UcAnimationPreview.Farben(GameTheme.ShippedAnimationScheme), UcAnimationPreview.Farben(unbekannt), "Probekarte");
            Assert.AreSame(Rahmenfarben.Zu(GameTheme.ShippedAnimationScheme), Rahmenfarben.Zu(unbekannt), "Rahmen");
        }

        /// <summary>Jeder Stil hat einen eigenen Ablauf und im Design-Fenster einen Namen samt Beschreibung.</summary>
        [TestMethod]
        public void EveryAnimationSchemeMovesDifferentlyAndIsDescribed()
        {
            var stile = Enum.GetValues<AnimationScheme>();

            Assert.AreEqual(stile.Length, stile.Select(Bewegungsablauf.Zu).Distinct().Count(), "Zwei Stile bewegen sich gleich.");

            foreach (var auswahl in new GameThemesViewModel().AnimationSchemes)
                Assert.IsTrue(auswahl.Name.Length > 0 && auswahl.Beschreibung.Length > 0, $"{auswahl.Schema} ist nicht beschrieben.");
        }

        /// <summary>
        /// M62: die Markierungen am Beamer tragen die Farbe des Designs - und bleiben dabei Markierungen. Das Schild „wählt"
        /// muss lesbar sein, sein Rahmen darf nicht im Goldrand der Kachel (#E8C87A) verschwinden.
        /// </summary>
        [TestMethod]
        public void TheMarkingFramesFollowTheDesignAndStayVisible()
        {
            var stile = Enum.GetValues<AnimationScheme>();

            Assert.AreEqual(stile.Length, stile.Select(s => Rahmenfarben.Zu(s).Richtig.Color).Distinct().Count(), "Zwei Stile teilen sich den Rahmen der Antwort.");
            Assert.AreEqual(stile.Length, stile.Select(s => Rahmenfarben.Zu(s).Waehler.Color).Distinct().Count(), "Zwei Stile teilen sich den Rahmen des Wählers.");

            var gold = Color.FromRgb(0xE8, 0xC8, 0x7A);

            foreach (var stil in stile)
            {
                ThemeBrushes.SetCurrent(new GameTheme { FolderName = "Probe", AnimationScheme = stil });

                var waehler = ((SolidColorBrush)new PlayerStatsContext().WaehlerBrush).Color;

                Assert.AreEqual(Rahmenfarben.Zu(stil).Waehler.Color, waehler, $"{stil}: die Kachel folgt dem Design nicht.");
                Assert.IsTrue(Kontrast(waehler, Color.FromRgb(0x11, 0x11, 0x11)) >= 4.5, $"{stil}: „wählt\" ist auf dem Schild schlecht lesbar.");
                Assert.IsTrue(Math.Abs(waehler.R - gold.R) + Math.Abs(waehler.G - gold.G) + Math.Abs(waehler.B - gold.B) >= 100,
                    $"{stil}: der Rahmen des Wählers verschwindet im Goldrand.");
            }
        }

        private static double Kontrast(Color a, Color b)
        {
            static double Kanal(byte k) => k / 255.0 is var c && c <= 0.03928 ? c / 12.92 : Math.Pow((k / 255.0 + 0.055) / 1.055, 2.4);
            static double Hell(Color c) => 0.2126 * Kanal(c.R) + 0.7152 * Kanal(c.G) + 0.0722 * Kanal(c.B);

            var (x, y) = (Hell(a), Hell(b));
            return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
        }
    }
}
