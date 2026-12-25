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

        private static void AssertNennt(string abschnitt, IEnumerable<string> namen)
        {
            var text = Regex.Match(Lies(), $"<section id=\"{abschnitt}\">.*?</section>", RegexOptions.Singleline).Value;

            Assert.AreNotEqual(string.Empty, text, $"Abschnitt „{abschnitt}“ fehlt im Handbuch.");

            var fehlend = namen.Where(n => !text.Contains($"<strong>{n}</strong>", StringComparison.Ordinal)).ToList();

            Assert.AreEqual(0, fehlend.Count, $"Fehlt im Handbuch, Abschnitt „{abschnitt}“: {string.Join(", ", fehlend)}");
        }

        private static string Lies()
        {
            var ordner = new DirectoryInfo(AppContext.BaseDirectory);

            while (ordner != null && !File.Exists(Path.Combine(ordner.FullName, "Quizzer.slnx")))
                ordner = ordner.Parent;

            Assert.IsNotNull(ordner, "Quizzer.slnx nicht gefunden.");
            return File.ReadAllText(Path.Combine(ordner.FullName, "handbuch.html"));
        }
    }
}
