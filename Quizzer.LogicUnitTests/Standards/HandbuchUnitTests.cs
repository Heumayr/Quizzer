using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Anzeige;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Minispiele;
using Quizzer.DataModels.Questions.Sonderregeln;
using System.Text.RegularExpressions;

namespace Quizzer.LogicUnitTests.Standards
{
    /// <summary>
    /// Das Handbuch (<c>handbuch.html</c>) nennt alles, was man im Programm waehlen kann (M51, Posten 8): es war
    /// zwei Monate hinter Minispielen, Sonderregeln und Jokern zurueck, ohne dass etwas rot wurde.
    /// </summary>
    [TestClass]
    public class HandbuchUnitTests
    {
        [TestMethod]
        public void EveryQuestionTypeIsInTheManual()
            => AssertNennt("fragetypen", QuestionTypeProfiles.All.Select(p => p.DisplayName));

        [TestMethod]
        public void EveryMinigameIsInTheManual()
            => AssertNennt("minispiele", MinigameProfiles.All.Select(p => p.DisplayName));

        [TestMethod]
        public void EverySpecialRuleIsInTheManual()
            => AssertNennt("sonderregeln", SpecialRuleProfiles.All.Select(p => p.DisplayName));

        [TestMethod]
        public void EveryJokerIsInTheManual()
            => AssertNennt("joker", Enum.GetValues<JokerKind>().Select(JokerTexte.Name));

        [TestMethod]
        public void EveryLinkInTheManualHasItsTargetAndEverySectionItsLink()
        {
            var html = Lies();
            var ziele = Regex.Matches(html, "<section id=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToList();
            var verweise = Regex.Matches(html, "href=\"#([a-z-]+)\"").Select(m => m.Groups[1].Value).Distinct().ToList();

            Assert.IsTrue(ziele.Count > 0, "Keine Abschnitte gefunden.");
            Assert.AreEqual(string.Empty, string.Join(", ", verweise.Except(ziele)), "Verweise ohne Ziel");
            Assert.AreEqual(string.Empty, string.Join(", ", ziele.Except(verweise)), "Abschnitte ohne Verweis");
        }

        /// <summary>Jedes Kürzel aus dem XAML steht im Abschnitt „Tasten" (M82) - geraten wird es sonst nie gefunden.</summary>
        [TestMethod]
        public void EveryKeyboardShortcutIsInTheManual()
        {
            var tasten = Abschnitt("tasten");
            var kuerzel = Directory.EnumerateFiles(Path.Combine(Wurzel(), "Quizzer"), "*.xaml", SearchOption.AllDirectories)
                .Where(d => !d.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !d.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
                .SelectMany(d => Regex.Matches(File.ReadAllText(d), "<base:WindowBase\\.InputBindings>.*?</base:WindowBase\\.InputBindings>", RegexOptions.Singleline))
                .SelectMany(m => Regex.Matches(m.Value, "<KeyBinding [^>]*>"))
                .Select(m => Taste(m.Value))
                .Distinct()
                .ToList();

            Assert.IsTrue(kuerzel.Count >= 8, $"Die Suche nach den Kürzeln greift nicht mehr: {string.Join(", ", kuerzel)}");

            // Strg+1 bis Strg+9 stehen als Bereich da.
            var fehlend = kuerzel.Where(k => !Regex.IsMatch(k, "<kbd>[2-9]</kbd>$") && !tasten.Contains(k, StringComparison.Ordinal));
            Assert.AreEqual(string.Empty, string.Join(", ", fehlend), "Fehlt im Handbuch, Abschnitt „tasten“");
        }

        private static string Taste(string bindung)
        {
            var name = Regex.Match(bindung, "\\bKey=\"([^\"]+)\"").Groups[1].Value switch
            {
                "Return" => "Enter",
                "Back" => "Rücktaste",
                "Delete" => "Entf",
                "Escape" => "Esc",
                ['D', var ziffer] => ziffer.ToString(),
                var taste => taste,
            };

            return bindung.Contains("Modifiers=\"Control\"", StringComparison.Ordinal) ? $"<kbd>Strg</kbd>+<kbd>{name}</kbd>" : $"<kbd>{name}</kbd>";
        }

        private static void AssertNennt(string abschnitt, IEnumerable<string> namen)
        {
            var text = Abschnitt(abschnitt);
            var fehlend = namen.Where(n => !text.Contains($"<strong>{n}</strong>", StringComparison.Ordinal)).ToList();

            Assert.AreEqual(0, fehlend.Count, $"Fehlt im Handbuch, Abschnitt „{abschnitt}“: {string.Join(", ", fehlend)}");
        }

        private static string Abschnitt(string id)
        {
            var text = Regex.Match(Lies(), $"<section id=\"{id}\">.*?</section>", RegexOptions.Singleline).Value;

            Assert.AreNotEqual(string.Empty, text, $"Abschnitt „{id}“ fehlt im Handbuch.");
            return text;
        }

        private static string Lies() => File.ReadAllText(Path.Combine(Wurzel(), "handbuch.html"));

        private static string Wurzel()
        {
            var ordner = new DirectoryInfo(AppContext.BaseDirectory);

            while (ordner != null && !File.Exists(Path.Combine(ordner.FullName, "Quizzer.slnx")))
                ordner = ordner.Parent;

            Assert.IsNotNull(ordner, "Quizzer.slnx nicht gefunden.");
            return ordner.FullName;
        }
    }
}
