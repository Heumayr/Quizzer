namespace Quizzer.Views.GameViews.Sub
{
    /// <summary>
    /// Die Dramaturgie der Siegerehrung: vom letzten Platz aufwärts einer nach dem anderen, dann eine Pause, dann der Sieger.
    /// Gleiche Plätze kommen gemeinsam - auch mehrere Sieger. Bei vielen Mitspielern rücken die Auftritte zusammen, damit
    /// niemand länger als gut vier Sekunden wartet.
    /// </summary>
    public static class Siegerehrungsablauf
    {
        private const int Beginn = 500;
        private const int Pause = 700;
        private const int SchrittHoechstens = 650;
        private const int AlleHoechstens = 3000;

        /// <summary>Gibt jeder Karte ihre Wartezeit in Millisekunden.</summary>
        public static void Verteile<T>(IReadOnlyCollection<T> karten, Func<T, int> platz, Action<T, int> setze)
        {
            var plaetze = karten.Select(platz).Where(p => p > 1).Distinct().OrderDescending().ToList();
            var schritt = plaetze.Count == 0 ? 0 : Math.Min(SchrittHoechstens, AlleHoechstens / plaetze.Count);

            foreach (var karte in karten)
            {
                var stelle = plaetze.IndexOf(platz(karte));

                setze(karte, stelle >= 0
                    ? Beginn + stelle * schritt
                    : Beginn + plaetze.Count * schritt + Pause);
            }
        }
    }
}
