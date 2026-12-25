using Quizzer.DataModels.Questions;

namespace Quizzer.Logic.Demo
{
    /// <summary>
    /// Das Bild für „Wo ist das?" (M54): der Himmel um den Polarstern, aus den Koordinaten der Sterne selbst gezeichnet. Eine
    /// Landkarte müsste mitgeliefert werden und trüge fremde Rechte.
    /// </summary>
    internal static class DemoSternenhimmel
    {
        internal const string Dateiname = "demo-sternenhimmel.png";

        private const int Breite = 900;
        private const int Hoehe = 720;
        private const int PolX = 450;
        private const int PolY = 330;
        private const double PunkteJeGrad = 9;

        private readonly record struct Stern(double Stunden, double Grad, int Radius);

        private static readonly Stern Polarstern = new(2.53, 89.26, 5);

        /// <summary>Der mittlere Stern des Himmels-W.</summary>
        private static readonly Stern KassiopeiaMitte = new(0.95, 60.72, 5);

        private static readonly Stern[] Sterne =
        [
            Polarstern, KassiopeiaMitte,
            // Kassiopeia
            new(0.15, 59.15, 5), new(0.68, 56.54, 5), new(1.43, 60.24, 4), new(1.91, 63.67, 3),
            // Großer Wagen
            new(11.06, 61.75, 6), new(11.03, 56.38, 5), new(11.90, 53.69, 5), new(12.26, 57.03, 4),
            new(12.90, 55.96, 6), new(13.40, 54.93, 5), new(13.79, 49.31, 6),
            // Kleiner Wagen
            new(17.54, 86.59, 2), new(16.77, 82.04, 2), new(15.73, 77.79, 2), new(16.29, 75.76, 2),
            new(14.85, 74.16, 5), new(15.35, 71.83, 4),
        ];

        internal static Bildpunkt ZielPolarstern => Anteil(Polarstern);

        internal static Bildpunkt ZielKassiopeia => Anteil(KassiopeiaMitte);

        internal static DemoBilder.Farbe[,] Zeichne()
        {
            var bild = new DemoBilder.Farbe[Breite, Hoehe];
            var nacht = new DemoBilder.Farbe(9, 14, 38);

            for (var x = 0; x < Breite; x++)
                for (var y = 0; y < Hoehe; y++)
                    bild[x, y] = nacht;

            // Fester Startwert: das Bild soll auf jedem Rechner dasselbe sein.
            var zufall = new Random(54);
            for (var i = 0; i < 260; i++)
                Punkt(bild, zufall.Next(Breite), zufall.Next(Hoehe), 1, new DemoBilder.Farbe(120, 128, 155));

            foreach (var stern in Sterne)
            {
                var (x, y) = Lage(stern);
                Punkt(bild, x, y, stern.Radius, new DemoBilder.Farbe(255, 250, 225));
            }

            return bild;
        }

        /// <summary>Blick nach Norden, der Große Wagen unten: der Pol in der Mitte, die Stunden gegen den Uhrzeigersinn.</summary>
        private static (int X, int Y) Lage(Stern stern)
        {
            var abstand = (90 - stern.Grad) * PunkteJeGrad;
            var winkel = (stern.Stunden - 12.3) * Math.PI / 12;

            return ((int)Math.Round(PolX + abstand * Math.Sin(winkel)), (int)Math.Round(PolY + abstand * Math.Cos(winkel)));
        }

        private static Bildpunkt Anteil(Stern stern)
        {
            var (x, y) = Lage(stern);

            return new Bildpunkt((x + 0.5) / Breite, (y + 0.5) / Hoehe);
        }

        private static void Punkt(DemoBilder.Farbe[,] bild, int mitteX, int mitteY, int radius, DemoBilder.Farbe farbe)
        {
            for (var x = Math.Max(0, mitteX - radius); x <= Math.Min(Breite - 1, mitteX + radius); x++)
                for (var y = Math.Max(0, mitteY - radius); y <= Math.Min(Hoehe - 1, mitteY + radius); y++)
                    if ((x - mitteX) * (x - mitteX) + (y - mitteY) * (y - mitteY) <= radius * radius)
                        bild[x, y] = farbe;
        }
    }
}
