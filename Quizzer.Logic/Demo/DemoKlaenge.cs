namespace Quizzer.Logic.Demo
{
    /// <summary>
    /// Die Töne der Demospiele (M66), selbst gerechnet wie die Lieder: ein Morsezeichen und eine Turmuhr. Die Dateinamen verraten
    /// die Lösung nicht.
    /// </summary>
    internal static class DemoKlaenge
    {
        /// <summary>Dreimal kurz, dreimal lang, dreimal kurz.</summary>
        internal const string Morsezeichen = "demo-klang-1.wav";

        internal const string Turmuhr = "demo-klang-2.wav";

        /// <summary>So oft schlägt die Turmuhr - die Lösung der Frage dazu.</summary>
        internal const int Glockenschlaege = 7;

        /// <summary>Länge eines kurzen Zeichens in Sekunden; ein langes dauert drei davon, wie beim Morsen vereinbart.</summary>
        private const double Kurz = 0.12;

        private const double SekundenJeSchlag = 1.4;

        internal static IReadOnlyList<(string Dateiname, Func<byte[]> Baue)> Alle { get; } =
        [
            (Morsezeichen, () => DemoLieder.Wav([.. Morse("... --- ..."), .. Stille(1), .. Morse("... --- ...")])),
            (Turmuhr, () => DemoLieder.Wav([.. Enumerable.Range(0, Glockenschlaege).SelectMany(_ => Glocke())])),
        ];

        private static IEnumerable<short> Morse(string zeichen)
            => zeichen.SelectMany(z => z switch
            {
                '.' => Pieps(Kurz).Concat(Stille(Kurz)),
                '-' => Pieps(3 * Kurz).Concat(Stille(Kurz)),
                // Mit der Pause hinter dem letzten Zeichen sind es die drei Längen zwischen zwei Buchstaben.
                _ => Stille(2 * Kurz),
            });

        private static IEnumerable<short> Pieps(double sekunden)
            => Rechne(sekunden, t => 0.4 * Math.Sin(2 * Math.PI * 620 * t) * Math.Min(1, Math.Min(t, sekunden - t) / 0.005));

        private static IEnumerable<short> Stille(double sekunden) => Rechne(sekunden, _ => 0);

        /// <summary>Ein Schlag aus den Teiltönen einer Glocke; die tiefen klingen länger nach als die hohen.</summary>
        private static IEnumerable<short> Glocke()
        {
            (double Verhaeltnis, double Staerke, double Abfall)[] teiltoene = [(0.5, 0.25, 1.2), (1, 0.3, 1.8), (1.2, 0.2, 2.4), (1.5, 0.12, 3), (2, 0.18, 3.6)];

            return Rechne(SekundenJeSchlag, t =>
                teiltoene.Sum(x => x.Staerke * Math.Sin(2 * Math.PI * 330 * x.Verhaeltnis * t) * Math.Exp(-x.Abfall * t))
                * Math.Min(1, t / 0.004) * Math.Min(1, (SekundenJeSchlag - t) / 0.05));
        }

        private static IEnumerable<short> Rechne(double sekunden, Func<double, double> welle)
            => Enumerable.Range(0, (int)(sekunden * DemoLieder.Abtastrate)).Select(i => (short)(welle((double)i / DemoLieder.Abtastrate) * 30000));
    }
}
