using System.Globalization;
using System.Text.RegularExpressions;

namespace Quizzer.DataModels.Questions.Minispiele
{
    /// <summary>Ein Wert aus einer Zeile von „Höher oder tiefer“ (M53).</summary>
    /// <param name="Name">Was links vom Gleichheitszeichen steht.</param>
    /// <param name="Zahl">Womit verglichen wird.</param>
    /// <param name="Anzeige">Was rechts steht, samt Einheit und so, wie es eingetippt ist - aus 1969 wird nicht 1.969.</param>
    public sealed record VergleichsWert(string Name, decimal Zahl, string Anzeige);

    /// <summary>
    /// Liest die Zeilen „Eiffelturm = 330 m“ (M53). Deutsche Schreibweise: Komma vor den Nachkommastellen, Punkt nur als
    /// Tausendertrenner in Dreiergruppen. „2.5“ ist deshalb keine Zahl und zaehlt nicht - als 25 gelesen, verglich das Spiel falsch.
    /// </summary>
    public static partial class HoeherTieferWerte
    {
        private static readonly CultureInfo Deutsch = CultureInfo.GetCultureInfo("de-DE");

        [GeneratedRegex(@"^(?<zahl>[+\-−]?(?:\d{1,3}(?:\.\d{3})+|\d+)(?:,\d+)?)(?<einheit>(?:$|[^\d.,].*))$")]
        private static partial Regex Muster();

        /// <summary>Der Wert einer Zeile; <c>null</c>, wenn Name oder Zahl fehlt.</summary>
        public static VergleichsWert? Lies(string? zeile)
        {
            var text = (zeile ?? string.Empty).Trim();
            var trenner = text.LastIndexOf('=');

            if (trenner <= 0)
                return null;

            var name = text[..trenner].Trim();
            var rechts = text[(trenner + 1)..].Trim();
            var treffer = Muster().Match(rechts);

            if (name.Length == 0 || !treffer.Success
                || !decimal.TryParse(treffer.Groups["zahl"].Value.Replace('−', '-'), NumberStyles.Number, Deutsch, out var zahl))
                return null;

            return new(name, zahl, rechts);
        }

        public static bool Lesbar(string? zeile) => Lies(zeile) != null;
    }
}
