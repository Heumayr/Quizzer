namespace Quizzer.DataModels.Questions.Minispiele
{
    /// <summary>
    /// Ein Stueck Strich beim Montagsmaler (M53). Die Punkte liegen als x, y, x, y … auf einer Flaeche von
    /// <see cref="MalerBild.Breite"/> mal <see cref="MalerBild.Hoehe"/> - so passt dasselbe Bild auf jedes Telefon und den Beamer.
    /// </summary>
    /// <param name="Nummer">Die laufende Nummer am Telefon; dieselbe wie zuletzt setzt den Strich fort.</param>
    /// <param name="Farbe">Index in <see cref="MalerBild.Farben"/>.</param>
    /// <param name="Staerke">Index in <see cref="MalerBild.Staerken"/>.</param>
    public sealed record MalerStrich(int Nummer, int Farbe, int Staerke, IReadOnlyList<int> Punkte);

    /// <summary>Was der Maler getan hat.</summary>
    public enum MalerSchritt
    {
        Strich = 1,
        Zurueck = 2,
        Leeren = 3,
    }

    /// <summary>Ein angenommener Zug des Malers, gemeldet an den Beamer.</summary>
    public sealed record MalerZug(MalerSchritt Schritt, MalerStrich? Strich = null);

    /// <summary>Das Bild einer Runde Montagsmaler (M53) - am Server zum Pruefen und Nachladen, am Beamer zum Zeigen, dieselbe Rechnung.</summary>
    public sealed class MalerBild
    {
        public const int Breite = 1000;
        public const int Hoehe = 750;

        /// <summary>Hoechstens so viele Zahlen (x und y) in einer Abgabe - das Telefon schickt alle 100 ms ein Stueck.</summary>
        public const int MaxZahlenJeZug = 400;

        /// <summary>Hoechstens so viele Zahlen im ganzen Bild - weit mehr, als in fuenf Minuten jemand malt.</summary>
        public const int MaxZahlen = 60_000;

        /// <summary>Die Farben, in der Reihenfolge der Tasten am Telefon (<c>maler.js</c>); die letzte ist der Radierer.</summary>
        public static IReadOnlyList<string> Farben { get; } =
            ["#1F2937", "#DC2626", "#2563EB", "#16A34A", "#F59E0B", "#92400E", "#FFFFFF"];

        /// <summary>Die Strichstaerken: duenn, dick und der Radierer.</summary>
        public static IReadOnlyList<int> Staerken { get; } = [8, 24, 60];

        private readonly List<(int Nummer, int Farbe, int Staerke, List<int> Punkte)> striche = [];
        private int hoechsteNummer;
        private int zahlen;

        public int Anzahl => striche.Count;

        public IReadOnlyList<MalerStrich> Striche
            => striche.Select(s => new MalerStrich(s.Nummer, s.Farbe, s.Staerke, s.Punkte.ToList())).ToList();

        /// <summary>Wendet einen Zug an; <c>false</c>, wenn er ungueltig ist - dann bleibt das Bild, wie es war.</summary>
        public bool Wende(MalerZug zug)
        {
            ArgumentNullException.ThrowIfNull(zug);

            switch (zug.Schritt)
            {
                case MalerSchritt.Leeren:
                    striche.Clear();
                    zahlen = 0;
                    return true;

                case MalerSchritt.Zurueck when striche.Count > 0:
                    zahlen -= striche[^1].Punkte.Count;
                    striche.RemoveAt(striche.Count - 1);
                    return true;

                case MalerSchritt.Strich when zug.Strich is { } strich && Gueltig(strich):
                    if (striche.Count > 0 && striche[^1].Nummer == strich.Nummer)
                        striche[^1].Punkte.AddRange(strich.Punkte);
                    else if (strich.Nummer > hoechsteNummer)
                        striche.Add((strich.Nummer, strich.Farbe, strich.Staerke, strich.Punkte.ToList()));
                    else
                        return false;

                    hoechsteNummer = strich.Nummer;
                    zahlen += strich.Punkte.Count;
                    return true;

                default:
                    return false;
            }
        }

        private bool Gueltig(MalerStrich strich)
            => strich.Nummer > 0
               && strich.Farbe >= 0 && strich.Farbe < Farben.Count
               && strich.Staerke >= 0 && strich.Staerke < Staerken.Count
               && strich.Punkte.Count is >= 2 and <= MaxZahlenJeZug && strich.Punkte.Count % 2 == 0
               && zahlen + strich.Punkte.Count <= MaxZahlen
               && strich.Punkte.Where((_, i) => i % 2 == 0).All(x => x is >= 0 and <= Breite)
               && strich.Punkte.Where((_, i) => i % 2 == 1).All(y => y is >= 0 and <= Hoehe);
    }
}
