using Microsoft.VisualStudio.TestTools.UnitTesting;
using Quizzer.DataModels.Questions;

namespace Quizzer.LogicUnitTests.DataModels
{
    /// <summary>M77: aus den Notizen einer Frage werden Knöpfe - auch aus von Hand geschriebenen und aus alten.</summary>
    [TestClass]
    public sealed class QuellenlinksUnitTests
    {
        private static string Kurz(string? notizen) => string.Join(" | ", Quellenlinks.Lies(notizen).Select(l => $"{l.Beschriftung}={l.Adresse}"));

        [TestMethod]
        [DataRow(null, "")]
        [DataRow("Nur Text, www.orf.at zählt nicht, ftp://a.at auch nicht", "")]
        [DataRow("Siehe https://www.orf.at/a.", "orf.at=https://www.orf.at/a")]
        [DataRow("(https://de.wikipedia.org/wiki/Titanic_(1997))", "Wikipedia=https://de.wikipedia.org/wiki/Titanic_(1997)")]
        [DataRow("https://orf.at/a,b", "orf.at=https://orf.at/a,b")]
        [DataRow("Quellen: https://de.wikipedia.org/wiki/A, https://en.wikipedia.org/wiki/B,https://orf.at", "Wikipedia=https://de.wikipedia.org/wiki/A | Wikipedia 2=https://en.wikipedia.org/wiki/B | orf.at=https://orf.at/")]
        [DataRow("https://orf.at/a\r\nhttps://orf.at/a", "orf.at=https://orf.at/a")]
        [DataRow("Bild: „X“, Anna, CC0, https://commons.wikimedia.org/wiki/x\nhttps://orf.at/a", "orf.at=https://orf.at/a")]
        public void OnlyRealLinksBecomeButtons(string? notizen, string erwartet) => Assert.AreEqual(erwartet, Kurz(notizen));

        [TestMethod]
        public void TheLinesOfADraftLeadToASearchThatAlwaysOpens()
        {
            var notizen = Quellenlinks.Artikelzeile("Der Pate (Film) & Co") + "\r\n" + Quellenlinks.Videozeile("Der Pate Trailer deutsch");
            var links = Quellenlinks.Lies(notizen);

            CollectionAssert.AreEqual(new[] { "Wikipedia", "Video" }, links.Select(l => l.Beschriftung).ToArray());
            StringAssert.EndsWith(links[0].Adresse.AbsoluteUri, "go=Go&search=Der%20Pate%20%28Film%29%20%26%20Co");
            Assert.AreEqual("www.youtube.com", links[1].Adresse.Host);
        }

        [TestMethod]
        public void ALongListStopsSomewhere()
            => Assert.AreEqual(Quellenlinks.Max, Quellenlinks.Lies(string.Join("\n", Enumerable.Range(0, 30).Select(i => $"https://orf.at/{i}"))).Count);
    }
}
