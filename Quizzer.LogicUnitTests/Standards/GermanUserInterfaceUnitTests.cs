using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Text.RegularExpressions;

namespace Quizzer.LogicUnitTests.Standards
{
    /// <summary>
    /// Oberflaechentexte sind deutsch (<c>standards-allgemein.md</c> §1), und ein Fenster traegt
    /// einen Titel, keinen Klassennamen.
    /// <para>
    /// Gemessen 2026-09-06: zehn Fenster standen mit "MainWindow", "GamesView" oder
    /// "QuestionSelectorView" in der Taskleiste, und fuenf Verwaltungsfenster waren vollstaendig
    /// englisch beschriftet - bis hin zu "Diff. x / +:" als einziger Erklaerung fuer die
    /// Punkteformel. Beides faellt beim Entwickeln nicht auf, weil man weiss, was gemeint ist.
    /// </para>
    /// </summary>
    [TestClass]
    public class GermanUserInterfaceUnitTests
    {
        /// <summary>
        /// Englische Beschriftungen, die hier vorkamen. Verglichen wird der <b>ganze</b>
        /// Attributwert - "Save" schlaegt an, "Savepoint speichern" nicht.
        /// </summary>
        private static readonly string[] EnglischeBeschriftungen =
        [
            "Save", "Save and Close", "Close", "Add", "Remove", "Select", "Deselect", "Delete",
            "Edit", "New", "Cancel", "OK Cancel", "Start Game", "Add Game", "Remove Game",
            "Add Player", "Remove Player", "Refresh Grid", "Enable Building", "Reset Game Build",
            "Edit Selected", "Designation", "Category", "Difficulty", "Points", "Minus-Points",
            "Final Score", "Correct Answered", "Display Name", "Resource Filename", "StepText",
            "Question", "Questions", "Categories", "Players", "Games", "Game",
            // Diese standen bis 2026-09-06 auf dem Beamer bzw. in der Medienvorschau.
            // "Not Supported" war die schlimmste Stelle: sie erschien vor den Gaesten und sah
            // aus wie ein Absturz.
            "Not Supported", "Start all", "Stop all", "Close all", "Stop",
        ];

        private static string RepoRoot()
        {
            var verzeichnis = new DirectoryInfo(AppContext.BaseDirectory);

            while (verzeichnis != null && !File.Exists(Path.Combine(verzeichnis.FullName, "Quizzer.slnx")))
                verzeichnis = verzeichnis.Parent;

            Assert.IsNotNull(verzeichnis, "Quizzer.slnx nicht gefunden.");

            return verzeichnis!.FullName;
        }

        private static List<string> XamlDateien(string root)
        {
            var pfad = Path.Combine(root, "Quizzer");

            return Directory.EnumerateFiles(pfad, "*.xaml", SearchOption.AllDirectories)
                .Where(d => !d.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                         && !d.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
                .ToList();
        }

        /// <summary>
        /// Das Programm sagt „du" (M75, FP12). Ein grosses „Sie" mitten im Satz ist immer die Anrede; am Satzanfang kann es
        /// auch „sie" heissen und bleibt deshalb aussen vor.
        /// </summary>
        [TestMethod]
        public void NobodyIsAddressedFormally()
        {
            var root = RepoRoot();
            var anrede = new Regex(@"[a-zäöüß,“] (Sie|Ihnen|Ihr|Ihre[nmrs]?)\b");
            var trenner = Path.DirectorySeparatorChar;
            var funde = new List<string>();
            var zeilen = 0;

            foreach (var projekt in new[] { "Quizzer", "Quizzer.DataModels", "Quizzer.Logic", "Quizzer.Client", "Quizzer.Server", "LocalBuzzer.Service" })
            {
                foreach (var datei in Directory.EnumerateFiles(Path.Combine(root, projekt), "*.*", SearchOption.AllDirectories)
                    .Where(d => Path.GetExtension(d) is ".cs" or ".xaml" or ".js" or ".html")
                    .Where(d => !new[] { "obj", "bin", "Migrations", "lib" }.Any(o => d.Contains($"{trenner}{o}{trenner}"))))
                {
                    var text = Regex.Replace(File.ReadAllText(datei), @"<!--.*?-->|/\*.*?\*/|^\s*//.*?$", string.Empty,
                        RegexOptions.Singleline | RegexOptions.Multiline);
                    zeilen += text.Count(z => z == '\n');

                    // Nur in Zeichenketten und Attributen steht Anzeigetext; ein Kommentar hinter dem Code zaehlt nicht.
                    funde.AddRange(anrede.Matches(Regex.Replace(text, @"(?<=[;{})])\s*//.*?$", string.Empty, RegexOptions.Multiline))
                        .Select(m => $"{Path.GetFileName(datei)}: …{text.Substring(Math.Max(0, Math.Min(m.Index, text.Length - 60)), Math.Min(60, text.Length)).ReplaceLineEndings(" ")}"));
                }
            }

            Assert.IsTrue(zeilen > 10_000, $"Nur {zeilen} Zeilen gelesen - die Suche laeuft ins Leere.");
            Assert.AreEqual(string.Empty, string.Join("\n", funde), "Hier wird gesiezt.");
        }

        /// <summary>
        /// Kein Fenster traegt den Namen seiner Datei als Titel.
        /// </summary>
        [TestMethod]
        public void NoWindowIsTitledAfterItsOwnClass()
        {
            var root = RepoRoot();
            var funde = new List<string>();

            foreach (var datei in XamlDateien(root))
            {
                var name = Path.GetFileNameWithoutExtension(datei);
                var inhalt = File.ReadAllText(datei);

                // \s statt \b: eine Wortgrenze steht auch zwischen "DataGrid" und dem Punkt
                // in <DataGrid.Columns>, und der Block danach traegt weder IsReadOnly noch
                // CanUserDeleteRows - gemessen, das ergab zehn falsche Treffer.
                foreach (Match treffer in Regex.Matches(inhalt, "\\sTitle=\"([^\"{]+)\""))
                {
                    if (treffer.Groups[1].Value.Trim() == name)
                        funde.Add($"{Path.GetRelativePath(root, datei)}: Title=\"{name}\"");
                }
            }

            Assert.AreEqual(0, funde.Count,
                "Diese Fenster stehen mit ihrem Klassennamen in der Taskleiste: "
                + string.Join(", ", funde));
        }

        /// <summary>
        /// Keine Schaltflaeche und keine Spalte traegt eine englische Beschriftung.
        /// </summary>
        [TestMethod]
        public void NoLabelIsInEnglish()
        {
            var root = RepoRoot();
            var funde = new List<string>();

            foreach (var datei in XamlDateien(root))
            {
                var zeilen = File.ReadAllLines(datei);

                for (var i = 0; i < zeilen.Length; i++)
                {
                    if (zeilen[i].TrimStart().StartsWith("<!--"))
                        continue;

                    foreach (Match treffer in Regex.Matches(zeilen[i], "(Content|Header|ToolTip)=\"([^\"{]*)\""))
                    {
                        var wert = treffer.Groups[2].Value.Trim().TrimEnd(':');

                        if (EnglischeBeschriftungen.Contains(wert, StringComparer.Ordinal))
                            funde.Add($"{Path.GetRelativePath(root, datei)}:{i + 1} \"{wert}\"");
                    }
                }
            }

            Assert.AreEqual(0, funde.Count,
                "Oberflaechentexte sind deutsch (standards-allgemein.md §1). Englisch geblieben: "
                + string.Join(", ", funde));
        }

        /// <summary>
        /// <b>B55, erweitert durch F16-Runde (2026-09-09).</b> Jeder beschriftete Knopf traegt
        /// eine Erklaerung - inzwischen im <b>ganzen</b> Programm, nicht nur in den Abendfenstern.
        /// <para>
        /// Das Fragefenster ist die Maske, die der Spielleiter den ganzen Abend bedient, meist
        /// zum ersten Mal seit Wochen. Gemessen 2026-09-06: drei Knoepfe standen ohne
        /// Erklaerung da - "Zurueck (Ruecktaste)" zwischen zwei erklaerten, und die beiden
        /// Medienknoepfe "Abspielen"/"Anhalten", die es <b>nur</b> in diesem Fenster gibt
        /// (<c>ResourceViewerControl.SetMasterVisibility</c>).
        /// </para>
        /// <para>
        /// <b>Der Umfang ist zweimal gewachsen.</b> Am 2026-09-06 nachts vom Fragefenster auf
        /// alles, was am Abend offen ist; am 2026-09-09 auf alle Masken (Nutzerentscheidung
        /// F14). Nachgezaehlt wurden dabei <b>49</b> Knoepfe ohne Erklaerung in 14 Dateien -
        /// die vorher genannten "rund 34" stammten aus einer groben Zeilenzaehlung.
        /// </para>
        /// <para>
        /// <b>Warum das Gate jetzt tragen kann</b> (<c>standards-allgemein.md</c> §5): ein Gate
        /// ueber alle Fenster waere im September sofort rot gewesen und damit abgeschaltet.
        /// Erst weil der Bestand geschlossen ist, wird die Regel zur Regel.
        /// </para>
        /// </summary>
        [TestMethod]
        public void EveryLabelledButtonOfTheEveningWindowsExplainsItself()
        {
            var root = RepoRoot();
            var funde = new List<string>();
            var geprueft = 0;

            foreach (var datei in Maskendateien(root))
            {
                var inhalt = File.ReadAllText(datei);

                foreach (Match treffer in Regex.Matches(inhalt, "<Button\\b(.*?)(/>|>)", RegexOptions.Singleline))
                {
                    var block = treffer.Groups[1].Value;

                    if (!block.Contains("Content=", StringComparison.Ordinal))
                        continue;

                    geprueft++;

                    if (block.Contains("ToolTip", StringComparison.Ordinal))
                        continue;

                    var name = Regex.Match(block, "Content=\"([^\"]*)\"");

                    funde.Add($"{Path.GetRelativePath(root, datei)}: \"{name.Groups[1].Value}\"");
                }
            }

            Assert.IsTrue(geprueft >= 100,
                $"Es wurden nur {geprueft} Knoepfe geprueft - die Suche greift nicht mehr, "
                + "und die Zusicherung waere gruen, ohne irgendetwas zu messen.");

            Assert.AreEqual(0, funde.Count,
                "Diese Knoepfe stehen ohne Erklaerung da: "
                + string.Join(", ", funde));
        }

        /// <summary>
        /// Alle Masken des Programms.
        /// <para>
        /// <b>Bis zum 2026-09-09 waren es nur die Abendfenster</b>, und der Grund stand hier:
        /// von 110 beschrifteten Knoepfen trugen 67 keine Erklaerung, ein Gate ueber alle waere
        /// sofort rot gewesen. Der Nutzer hat am 2026-09-09 entschieden, den Rest nachzuziehen
        /// (F14) - damit faellt der Grund weg, und die Trennlinie mit ihm.
        /// </para>
        /// </summary>
        private static List<string> Maskendateien(string root)
        {
            var wurzel = Path.Combine(root, "Quizzer", "Views");

            Assert.IsTrue(Directory.Exists(wurzel), $"Nicht gefunden: {wurzel}");

            var dateien = Directory
                .EnumerateFiles(wurzel, "*.xaml", SearchOption.AllDirectories)
                .OrderBy(d => d, StringComparer.Ordinal)
                .ToList();

            // Ein leerer Ordner meldete sonst nichts und die Zusicherung waere gruen, ohne
            // etwas gesehen zu haben. Die Untergrenze der Knopfzahl oben faengt dasselbe noch
            // einmal ab.
            Assert.IsTrue(dateien.Count >= 20,
                $"Nur {dateien.Count} Masken gefunden - die Suche greift nicht mehr.");

            return dateien;
        }

        /// <summary>
        /// <b>Keine Liste laesst Zeilen loeschen, die das Speichern nicht loescht.</b>
        /// <para>
        /// <b>Gemessen 2026-09-07:</b> die Kategorienliste stand auf
        /// <c>CanUserDeleteRows</c> (Vorgabe ist <c>True</c>). Die Entf-Taste raeumte die Zeile
        /// aus der Liste, <c>SaveCategoriesAsync</c> schrieb nur die verbliebenen zurueck - die
        /// Kategorie blieb in der Datenbank. Es sah aus wie ein Loeschen und war keins.
        /// </para>
        /// <para>
        /// <b>Und ein echtes Loeschen waere hier besonders teuer:</b>
        /// <c>FK_QuestionBase_Category_CategoryId</c> steht auf CASCADE - mit der Kategorie
        /// gingen alle ihre Fragen samt Schritten und Ergebnissen.
        /// </para>
        /// <para>
        /// Die Zusicherung greift ueber alle Listen: wer eine neue mit Loeschtaste baut, muss
        /// entweder einen Loeschweg mitliefern oder sie ausdruecklich abschalten.
        /// </para>
        /// </summary>
        [TestMethod]
        public void NoGridOffersARowDeletionThatDoesNotReachTheDatabase()
        {
            var root = RepoRoot();
            var funde = new List<string>();
            var geprueft = 0;

            foreach (var datei in XamlDateien(root))
            {
                var inhalt = File.ReadAllText(datei);

                foreach (Match treffer in Regex.Matches(inhalt, "<DataGrid\\s(.*?)>", RegexOptions.Singleline))
                {
                    var block = treffer.Groups[1].Value;

                    // Nur die aenderbaren Listen: eine schreibgeschuetzte kann ohnehin nichts.
                    if (block.Contains("IsReadOnly=\"True\"", StringComparison.Ordinal))
                        continue;

                    geprueft++;

                    if (!block.Contains("CanUserDeleteRows", StringComparison.Ordinal))
                        funde.Add(Path.GetRelativePath(root, datei));
                }
            }

            Assert.IsTrue(geprueft >= 1,
                $"Es wurden {geprueft} aenderbare Listen geprueft - die Suche greift nicht mehr.");

            Assert.AreEqual(0, funde.Count,
                "Diese aenderbaren Listen erlauben das Loeschen einer Zeile mit der Entf-Taste, "
                + "ohne dass die Datenbank davon erfaehrt: " + string.Join(", ", funde));
        }

        /// <summary>
        /// Die Warnfarbe steht nur auf Knoepfen, die etwas zerstoeren.
        /// <para>
        /// <c>DangerButton</c> ist rot. Stand sie auch auf harmlosen Knoepfen, gewoehnt sich der
        /// Spielleiter daran und uebersieht sie dort, wo sie zaehlt. Gemessen 2026-09-06: in der
        /// Kategorienverwaltung trug ausgerechnet <b>Speichern</b> die Warnfarbe.
        /// </para>
        /// </summary>
        [TestMethod]
        public void TheDangerStyleIsOnlyOnDestructiveButtons()
        {
            var root = RepoRoot();
            var funde = new List<string>();

            var zerstoerend = new[] { "entfernen", "löschen", "zurücksetzen", "verwerfen" };

            foreach (var datei in XamlDateien(root))
            {
                var inhalt = File.ReadAllText(datei);

                foreach (Match knopf in Regex.Matches(inhalt, "<Button.*?/>", RegexOptions.Singleline))
                {
                    if (!knopf.Value.Contains("DangerButton", StringComparison.Ordinal))
                        continue;

                    var beschriftung = Regex.Match(knopf.Value, "Content=\"([^\"{]*)\"");

                    if (!beschriftung.Success)
                        continue;

                    var text = beschriftung.Groups[1].Value;

                    if (!zerstoerend.Any(w => text.Contains(w, StringComparison.OrdinalIgnoreCase)))
                        funde.Add($"{Path.GetRelativePath(root, datei)}: \"{text}\"");
                }
            }

            Assert.AreEqual(0, funde.Count,
                "Diese Knoepfe tragen die Warnfarbe, ohne etwas zu zerstoeren: "
                + string.Join(", ", funde));
        }

        /// <summary>
        /// Die Gegenrichtung: der Durchlauf liest wirklich Dateien und findet wirklich Titel.
        /// Ohne diese Probe waere gruen nicht von blind zu unterscheiden.
        /// </summary>
        [TestMethod]
        public void TheScanReadsRealWindows()
        {
            var root = RepoRoot();
            var dateien = XamlDateien(root);

            Assert.IsTrue(dateien.Count > 20,
                $"Nur {dateien.Count} XAML-Dateien gefunden - der Durchlauf greift ins Leere.");

            var mitTitel = dateien.Count(d =>
                Regex.IsMatch(File.ReadAllText(d), "\\sTitle=\"[^\"]+\""));

            Assert.IsTrue(mitTitel >= 10,
                $"Nur {mitTitel} Fenster mit Titel gefunden - das Muster greift nicht.");

            var mitBeschriftung = dateien.Count(d =>
                Regex.IsMatch(File.ReadAllText(d), "(Content|Header)=\"[^\"{]+\""));

            Assert.IsTrue(mitBeschriftung >= 10,
                $"Nur {mitBeschriftung} Dateien mit Beschriftungen - das Muster greift nicht.");
        }
    }
}
