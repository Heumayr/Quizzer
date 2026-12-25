namespace Quizzer.Logic.Raster
{
    /// <summary>
    /// Wird geworfen, wenn ein Raster verkleinert werden soll, in dessen wegfallenden Zellen
    /// bereits gespielt wurde. Die Ergebniszeilen verweisen mit NO ACTION auf die Zelle - das
    /// Loeschen scheitert dann in der Datenbank, und der Aufrufer haette einen halben Zustand.
    /// </summary>
    public sealed class GridShrinkBlockedException : Exception
    {
        public GridShrinkBlockedException(int playedCells)
            : base($"Das Spielfeld lässt sich nicht verkleinern: in {playedCells} der "
                 + "wegfallenden Zellen wurde schon gespielt. Zuerst die Ergebnisse "
                 + "zurücksetzen, dann verkleinern.")
        {
            PlayedCells = playedCells;
        }

        /// <summary>Wie viele der wegfallenden Zellen schon Ergebnisse tragen.</summary>
        public int PlayedCells { get; }
    }
}
