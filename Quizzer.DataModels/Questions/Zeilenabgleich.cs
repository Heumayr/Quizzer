namespace Quizzer.DataModels.Questions
{
    /// <summary>Welche neue Zeile zu welcher alten gehört (M81) - an der alten hängen Bild, Ton und Verlauf.</summary>
    internal static class Zeilenabgleich
    {
        /// <summary>
        /// Je neuer Zeile die Stelle der alten, <c>null</c> für eine wirklich neue. Erst gilt derselbe Text, dann derselbe Platz -
        /// so nimmt eine verschobene Antwort ihr Bild mit, und eine umformulierte behält es.
        /// </summary>
        public static int?[] Ordne(IReadOnlyList<string> alte, IReadOnlyList<string> neue)
        {
            var ergebnis = new int?[neue.Count];
            var frei = Enumerable.Range(0, alte.Count).ToHashSet();

            for (var i = 0; i < neue.Count; i++)
            {
                for (var a = 0; a < alte.Count && ergebnis[i] == null; a++)
                    if (frei.Contains(a) && string.Equals(alte[a].Trim(), neue[i].Trim(), StringComparison.CurrentCultureIgnoreCase))
                        ergebnis[i] = a;

                if (ergebnis[i] is { } gefunden)
                    frei.Remove(gefunden);
            }

            for (var i = 0; i < neue.Count; i++)
                if (ergebnis[i] == null && frei.Remove(i))
                    ergebnis[i] = i;

            return ergebnis;
        }
    }
}
