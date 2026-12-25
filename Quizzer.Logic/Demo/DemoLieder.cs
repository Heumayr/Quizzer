using System.Text;

namespace Quizzer.Logic.Demo
{
    /// <summary>
    /// Die Lieder für „Lied erkennen" (M54): gemeinfreie Melodien, als WAV selbst erzeugt - eine Aufnahme mitzuliefern verletzte
    /// fremde Rechte.
    /// </summary>
    internal static class DemoLieder
    {
        internal const int Abtastrate = 22050;

        /// <param name="Dateiname">Unter diesem Namen im Ressourcenordner; er verrät das Lied nicht.</param>
        /// <param name="Schlag">Dauer einer Viertel in Sekunden.</param>
        /// <param name="Noten">Halbtöne über dem eingestrichenen C und Dauer in Vierteln.</param>
        internal sealed record Lied(string Dateiname, double Schlag, (int Ton, double Dauer)[] Noten);

        internal static readonly Lied Entchen = new("demo-lied-1.wav", 0.32,
        [
            (0, 1), (2, 1), (4, 1), (5, 1), (7, 2), (7, 2),
            (9, 1), (9, 1), (9, 1), (9, 1), (7, 4),
            (9, 1), (9, 1), (9, 1), (9, 1), (7, 4),
            (5, 1), (5, 1), (5, 1), (5, 1), (4, 2), (4, 2),
            (2, 1), (2, 1), (2, 1), (2, 1), (0, 4),
        ]);

        internal static readonly Lied Freude = new("demo-lied-2.wav", 0.42,
        [
            (4, 1), (4, 1), (5, 1), (7, 1), (7, 1), (5, 1), (4, 1), (2, 1),
            (0, 1), (0, 1), (2, 1), (4, 1), (4, 1.5), (2, 0.5), (2, 2),
            (4, 1), (4, 1), (5, 1), (7, 1), (7, 1), (5, 1), (4, 1), (2, 1),
            (0, 1), (0, 1), (2, 1), (4, 1), (2, 1.5), (0, 0.5), (0, 2),
        ]);

        internal static IReadOnlyList<Lied> Alle { get; } = [Entchen, Freude];

        internal static byte[] Wav(Lied lied) => Wav([.. lied.Noten.SelectMany(n => Ton(n.Ton, n.Dauer * lied.Schlag))]);

        /// <summary>Mono, 16 Bit.</summary>
        internal static byte[] Wav(short[] werte)
        {
            var laenge = werte.Length * sizeof(short);

            using var ziel = new MemoryStream();
            using var schreiber = new BinaryWriter(ziel, Encoding.ASCII);

            schreiber.Write("RIFF"u8);
            schreiber.Write(36 + laenge);
            schreiber.Write("WAVEfmt "u8);
            schreiber.Write(16);
            schreiber.Write((short)1);  // PCM
            schreiber.Write((short)1);  // mono
            schreiber.Write(Abtastrate);
            schreiber.Write(Abtastrate * sizeof(short));
            schreiber.Write((short)sizeof(short));
            schreiber.Write((short)16);
            schreiber.Write("data"u8);
            schreiber.Write(laenge);

            foreach (var wert in werte)
                schreiber.Write(wert);

            schreiber.Flush();

            return ziel.ToArray();
        }

        /// <summary>Grundton mit zwei Obertönen, angeschlagen und ausklingend - ohne das Ausklingen knackt jeder Notenwechsel.</summary>
        private static IEnumerable<short> Ton(int halbtoene, double sekunden)
        {
            var frequenz = 261.63 * Math.Pow(2, halbtoene / 12.0);
            var anzahl = (int)(sekunden * Abtastrate);

            for (var i = 0; i < anzahl; i++)
            {
                var t = (double)i / Abtastrate;
                var phase = 2 * Math.PI * frequenz * t;
                var welle = Math.Sin(phase) + 0.4 * Math.Sin(2 * phase) + 0.15 * Math.Sin(3 * phase);
                var huelle = Math.Min(1, t / 0.01) * Math.Exp(-2.5 * t) * Math.Min(1, (sekunden - t) / 0.02);

                yield return (short)(welle * huelle * 16000);
            }
        }
    }
}
