namespace Quizzer.DataModels.Questions
{
    /// <summary>Ein Begriff samt weiterer Schreibweisen; angezeigt wird immer <see cref="Name"/>.</summary>
    public sealed record Begriff(string Name, IReadOnlyList<string> Schreibweisen)
    {
        /// <summary>Der Name und alles, was genauso gilt.</summary>
        public IEnumerable<string> Alle => Schreibweisen.Prepend(Name);
    }

    /// <summary>
    /// Die Liste, wie sie an „Top 10" und „Freitext für alle" gespeichert ist: je Zeile ein Begriff, weitere Schreibweisen
    /// dahinter mit <c>|</c> getrennt („USA | Vereinigte Staaten").
    /// </summary>
    public static class Begriffsliste
    {
        public const char Trenner = '|';

        public static IReadOnlyList<Begriff> Lies(string? text)
            => (text ?? string.Empty)
                .Split('\n')
                .Select(zeile => zeile.Split(Trenner, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .Where(teile => teile.Length > 0)
                .Select(teile => new Begriff(teile[0], teile[1..]))
                .ToList();

        /// <summary>Begriffe, die der Vergleich nicht auseinanderhält - bei „Top 10" ließe sich einer davon nie aufdecken.</summary>
        public static IReadOnlyList<string> Doppelte(IReadOnlyList<Begriff> liste)
            => liste.SelectMany(b => b.Alle.Select(Antwortvergleich.Normalisiere).Distinct().Select(n => (n, b.Name)))
                .GroupBy(p => p.n)
                .Where(g => g.Key.Length > 0 && g.Count() > 1)
                .Select(g => g.Last().Name)
                .Distinct()
                .ToList();
    }
}
