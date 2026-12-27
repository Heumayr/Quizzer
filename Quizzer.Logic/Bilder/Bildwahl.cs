using System.Text.RegularExpressions;

namespace Quizzer.Logic.Bilder
{
    /// <summary>
    /// Welcher Treffer vorne steht. Das Titelbild des deutschen Artikels ist nicht immer das richtige: bei Filmen fehlt das Plakat, und
    /// Orte führen oft Lagekarte, Wappen oder Flagge (gemessen, M80: Linz, Graz, Wien, Venedig) - die sagt als Lösungsbild niemandem etwas.
    /// </summary>
    internal static partial class Bildwahl
    {
        [GeneratedRegex(@"karte|\bmap\b|wappen|coat of arms|flagge|fahne|\bflag\b|umriss|\blogo\b", RegexOptions.IgnoreCase)]
        private static partial Regex Verlangt();

        /// <summary>„Hallstatt im Bezirk GM.png", „Karte A Ooe L.svg", „Tirol in Austria and Italy.svg".</summary>
        [GeneratedRegex(@"\bkarte\b|lagekarte|\bim bezirk\b|\bmap\b|\blocator\b|\blocation\b|\beinzugsgebiet\b|\bgliederung\b|\bin\b.*\.svg$|wappen|\bcoa\b|coat of arms", RegexOptions.IgnoreCase)]
        private static partial Regex KarteOderWappen();

        [GeneratedRegex(@"\bflag\b|\bflagge\b|\bfahne\b", RegexOptions.IgnoreCase)]
        private static partial Regex Flagge();

        /// <summary>Ein Foto der Sache - oder das Sinnbild, wenn genau danach gesucht wurde („Flagge Perus").</summary>
        public static bool ZeigtSache(string worte, Bildtreffer bild)
            => Verlangt().IsMatch(worte) || !(KarteOderWappen().IsMatch(Name(bild)) || Flagge().IsMatch(Name(bild)));

        /// <summary>Das Titelbild aus beiden Artikeln. Fehlt ein Foto, passt noch die Flagge - für ein Land ist sie das übliche Bild.</summary>
        public static Bildtreffer? Titelbild(string worte, Bildtreffer? deutsch, Bildtreffer? englisch)
        {
            // Das geschützte Titelbild ist das Plakat oder Cover selbst, das freie Bild daneben zeigt nur etwas Verwandtes.
            if (englisch is { NichtFrei: true })
                return englisch;

            var beide = new[] { deutsch, englisch }.OfType<Bildtreffer>().ToList();
            return beide.FirstOrDefault(b => ZeigtSache(worte, b)) ?? beide.FirstOrDefault(b => Flagge().IsMatch(Name(b)));
        }

        /// <summary>Zieht das beste Titelbild vor. Alle anderen Treffer bleiben, in ihrer Ordnung.</summary>
        /// <param name="gleicheSache">Ob der englische Artikel sicher dieselbe Sache meint: nur dann geht sein Plakat vor.</param>
        public static void Ordne(string worte, List<Bildtreffer> treffer, bool gleicheSache)
        {
            var englisch = treffer.FirstOrDefault(t => t.Wiki == Bildersuche.Englisch);

            if (englisch is { NichtFrei: true } && !gleicheSache)
                englisch = null;

            var bestes = Titelbild(worte, treffer.FirstOrDefault(t => t.Wiki == Bildersuche.Deutsch), englisch)
                ?? (treffer.Count == 0 || ZeigtSache(worte, treffer[0]) ? null : treffer.FirstOrDefault(t => t.Wiki == Bildersuche.Commons && ZeigtSache(worte, t)));

            if (bestes != null && treffer.Remove(bestes))
                treffer.Insert(0, bestes);
        }

        private static string Name(Bildtreffer bild) => bild.Datei.Replace('_', ' ');
    }
}
