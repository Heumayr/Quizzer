using System.Globalization;
using System.Text;

namespace Quizzer.DataModels.Questions
{
    /// <summary>
    /// Ob eine getippte Antwort gemeint ist wie die hinterlegte (M54): Groß- und Kleinschreibung, Akzente, Umlautschreibweise,
    /// Satzzeichen und ein Artikel davor zählen nicht, dazu verzeiht er je nach Länge ein bis zwei Tippfehler. Ziffern müssen
    /// stimmen - 1989 ist kein vertipptes 1998. Das Ergebnis ist immer nur ein Vorschlag für die Spielleitung.
    /// </summary>
    public static class Antwortvergleich
    {
        private static readonly HashSet<string> Artikel =
            ["der", "die", "das", "den", "dem", "ein", "eine", "einen", "the", "a", "an"];

        public static bool Passt(string? antwort, string? soll) => Fehler(antwort, soll) != null;

        /// <summary>Der Begriff, der am besten passt; <c>null</c>, wenn keiner passt oder zwei gleich gut.</summary>
        public static Begriff? Finde(string? antwort, IEnumerable<Begriff> liste)
        {
            var treffer = liste
                .Select(b => (Begriff: b, Fehler: b.Alle.Min(s => Fehler(antwort, s))))
                .Where(t => t.Fehler != null)
                .OrderBy(t => t.Fehler)
                .Take(2)
                .ToList();

            return treffer.Count == 0 || (treffer.Count == 2 && treffer[0].Fehler == treffer[1].Fehler) ? null : treffer[0].Begriff;
        }

        /// <summary>Wie viele Tippfehler zwischen den beiden liegen; <c>null</c>, wenn es zu viele sind.</summary>
        internal static int? Fehler(string? antwort, string? soll)
        {
            var a = Normalisiere(antwort);
            var b = Normalisiere(soll);

            if (a.Length == 0 || b.Length == 0)
                return null;

            if (a == b)
                return 0;

            if (Ziffern(a) != Ziffern(b))
                return null;

            var abstand = Abstand(a, b);

            // Nach der kuerzeren Laenge: sonst gaelte „Rom" schon als „Roma" mit einem Fehler.
            return abstand <= Erlaubt(Math.Min(a.Length, b.Length)) ? abstand : null;
        }

        /// <summary>Kurze Wörter müssen stimmen - Iran ist nicht Irak, Haus nicht Maus.</summary>
        private static int Erlaubt(int laenge) => laenge switch { <= 4 => 0, <= 8 => 1, _ => 2 };

        private static string Ziffern(string text) => string.Concat(text.Where(char.IsDigit));

        public static string Normalisiere(string? text)
        {
            var ausgeschrieben = (text ?? string.Empty).Trim().ToLowerInvariant()
                .Replace("ä", "ae").Replace("ö", "oe").Replace("ü", "ue").Replace("ß", "ss");

            var ohneAkzente = new StringBuilder();

            foreach (var zeichen in ausgeschrieben.Normalize(NormalizationForm.FormD))
            {
                if (char.IsLetterOrDigit(zeichen))
                    ohneAkzente.Append(zeichen);
                else if (CharUnicodeInfo.GetUnicodeCategory(zeichen) != UnicodeCategory.NonSpacingMark)
                    ohneAkzente.Append(' ');
            }

            var woerter = ohneAkzente.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);

            // Der Artikel faellt nur weg, wenn danach noch etwas steht („Die" allein bleibt eine Antwort).
            return string.Concat(woerter.Length > 1 && Artikel.Contains(woerter[0]) ? woerter[1..] : woerter);
        }

        /// <summary>Damerau-Levenshtein: zwei vertauschte Nachbarn zählen als ein Fehler, so vertippt man sich am Telefon.</summary>
        private static int Abstand(string a, string b)
        {
            var d = new int[a.Length + 1, b.Length + 1];

            for (var i = 0; i <= a.Length; i++)
                d[i, 0] = i;

            for (var j = 0; j <= b.Length; j++)
                d[0, j] = j;

            for (var i = 1; i <= a.Length; i++)
            {
                for (var j = 1; j <= b.Length; j++)
                {
                    var ersetzen = d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1);
                    d[i, j] = Math.Min(ersetzen, Math.Min(d[i - 1, j], d[i, j - 1]) + 1);

                    if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                        d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
                }
            }

            return d[a.Length, b.Length];
        }
    }
}
