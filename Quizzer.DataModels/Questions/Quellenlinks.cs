using System.Text.RegularExpressions;

namespace Quizzer.DataModels.Questions
{
    /// <summary>Ein Link aus den Notizen, wie ihn der Spielleiter als Knopf sieht.</summary>
    public sealed record Quellenlink(string Beschriftung, Uri Adresse);

    /// <summary>
    /// Die Links in den Notizen einer Frage (M77). Sie stehen dort als Text und nicht in einer eigenen Spalte: so gelten auch
    /// von Hand eingetragene, und der Abgleich bleibt, wie er ist.
    /// </summary>
    public static partial class Quellenlinks
    {
        public const int Max = 8;

        private const string Artikel = "Wikipedia: ";
        private const string Video = "Video: ";

        /// <summary>Der Beginn einer Bildnachweis-Zeile; ihre Adresse ist keine Quelle zur Frage.</summary>
        public const string Bildnachweis = "Bild: ";

        // Ein Komma gehört zur Adresse, außer es trennt sie von der nächsten.
        [GeneratedRegex(@"https?://(?:(?![,;]\s*https?://)[^\s<>""„“”])+", RegexOptions.IgnoreCase)]
        private static partial Regex Adresse();

        /// <summary>
        /// Geht auf die Suche mit „go": gibt es den Artikel, landet man darin, sonst bei den Treffern. Ein Titel, den die KI nur
        /// ungefähr trifft, führt so nicht ins Leere.
        /// </summary>
        public static string Artikelzeile(string titel)
            => Artikel + "https://de.wikipedia.org/wiki/Special:Search?go=Go&search=" + Uri.EscapeDataString(titel);

        public static string Videozeile(string suchworte)
            => Video + "https://www.youtube.com/results?search_query=" + Uri.EscapeDataString(suchworte);

        public static IReadOnlyList<Quellenlink> Lies(string? notizen)
        {
            var links = new List<Quellenlink>();

            foreach (var zeile in (notizen ?? string.Empty).Split('\n').Where(z => !z.StartsWith(Bildnachweis, StringComparison.Ordinal)))
            {
                foreach (Match fund in Adresse().Matches(zeile))
                {
                    if (!Uri.TryCreate(OhneSatzzeichen(fund.Value), UriKind.Absolute, out var adresse) || links.Any(l => l.Adresse == adresse))
                        continue;

                    var name = zeile.StartsWith(Video, StringComparison.Ordinal) ? "Video" : Name(adresse);
                    var gleiche = links.Count(l => l.Beschriftung == name || l.Beschriftung.StartsWith(name + " ", StringComparison.Ordinal));
                    links.Add(new Quellenlink(gleiche == 0 ? name : $"{name} {gleiche + 1}", adresse));

                    if (links.Count == Max)
                        return links;
                }
            }

            return links;
        }

        private static string Name(Uri adresse)
        {
            var rechner = adresse.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? adresse.Host[4..] : adresse.Host;
            return rechner.EndsWith(".wikipedia.org", StringComparison.OrdinalIgnoreCase) ? "Wikipedia" : rechner;
        }

        /// <summary>Der Punkt am Satzende gehört nicht zur Adresse, die Klammer in „Titanic_(1997)" schon.</summary>
        private static string OhneSatzzeichen(string text)
        {
            while (text.Length > 0 && (text[^1] is '.' or ',' or ';' or ':' or '!' or '?' or '\''
                || text[^1] == ')' && text.Count(z => z == ')') > text.Count(z => z == '(')))
                text = text[..^1];

            return text;
        }
    }
}
