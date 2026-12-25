namespace Quizzer.DataModels.Questions.Minispiele
{
    /// <summary>
    /// Die Tafeln der Partyspiele (M53): waehrend einer Runde nur, wer abgegeben hat - nie was; danach die Punkte je Spieler mit
    /// einem Satz, die meisten markiert.
    /// </summary>
    public static class Partytafel
    {
        /// <param name="fertig">Was bei dem steht, der abgegeben hat, etwa „✓ abgestimmt“.</param>
        public static IReadOnlyList<ReaktionTafelZeile> Eingang(
            IReadOnlySet<Guid> abgegeben, string fertig, IEnumerable<(Guid Id, string Name)> spieler)
        {
            ArgumentNullException.ThrowIfNull(abgegeben);
            ArgumentNullException.ThrowIfNull(spieler);

            return spieler
                .OrderBy(s => s.Name, StringComparer.CurrentCulture)
                .Select(s => new ReaktionTafelZeile(s.Name, abgegeben.Contains(s.Id) ? fertig : "…", false))
                .ToList();
        }

        /// <param name="satz">Was neben dem Namen steht.</param>
        /// <param name="ende">Erst am Ende markiert die Tafel den Sieger.</param>
        public static IReadOnlyList<ReaktionTafelZeile> Punkte(
            IReadOnlyDictionary<Guid, Punktevorschlag> vorschlaege, IEnumerable<(Guid Id, string Name)> spieler,
            Func<Guid, string> satz, bool ende)
        {
            ArgumentNullException.ThrowIfNull(vorschlaege);
            ArgumentNullException.ThrowIfNull(spieler);
            ArgumentNullException.ThrowIfNull(satz);

            var beste = vorschlaege.Values.Select(v => v.Punkte).DefaultIfEmpty(0).Max();

            return spieler
                .Select(s => (s.Id, s.Name, Punkte: vorschlaege.GetValueOrDefault(s.Id)?.Punkte ?? 0))
                .OrderByDescending(z => z.Punkte)
                .ThenBy(z => z.Name, StringComparer.CurrentCulture)
                .Select(z => new ReaktionTafelZeile(z.Name, satz(z.Id), ende && beste > 0 && z.Punkte == beste))
                .ToList();
        }
    }
}
