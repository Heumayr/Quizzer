using Quizzer.DataModels.Enumerations;

namespace Quizzer.DataModels.Questions
{
    /// <summary>
    /// Legt ein Raster aus Kacheln über das ganze Bild (M78), auf Schritte verteilt. Das Ergebnis sind gewöhnliche Flächen: sie lassen
    /// sich danach einzeln wegnehmen und drehen, und am Beamer gibt es keinen zweiten Weg.
    /// </summary>
    public static class RevealTiles
    {
        public static List<RevealArea> Create(int columns, int rows, int steps, RevealTileOrder order, Random random)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
            ArgumentOutOfRangeException.ThrowIfLessThan(rows, 1);
            ArgumentNullException.ThrowIfNull(random);

            var kacheln = (from zeile in Enumerable.Range(0, rows)
                           from spalte in Enumerable.Range(0, columns)
                           select (spalte, zeile)).ToList();

            // Der Zufall entscheidet auch unter gleich weit entfernten - sonst fielen Ringe immer im selben Muster.
            var gemischt = kacheln.OrderBy(_ => random.Next()).ToList();

            var folge = order switch
            {
                RevealTileOrder.RowByRow => kacheln,
                RevealTileOrder.InsideOut => [.. gemischt.OrderBy(Abstand)],
                RevealTileOrder.OutsideIn => [.. gemischt.OrderByDescending(Abstand)],
                _ => gemischt,
            };

            steps = Math.Clamp(steps, 1, folge.Count);

            return [.. folge.Select((k, i) => new RevealArea(
                (double)k.spalte / columns, (double)k.zeile / rows, 1.0 / columns, 1.0 / rows, null, i * steps / folge.Count))];

            double Abstand((int spalte, int zeile) k)
            {
                var x = (k.spalte + 0.5) / columns - 0.5;
                var y = (k.zeile + 0.5) / rows - 0.5;

                return Math.Round(x * x + y * y, 6);
            }
        }
    }
}
