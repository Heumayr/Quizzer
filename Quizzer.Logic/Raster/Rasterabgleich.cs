using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Controller.TypedControllers;

namespace Quizzer.Logic.Raster
{
    /// <summary>
    /// Bringt Kopfzeilen und Zellen eines Spiels auf seine Breite und Höhe, in der Datenbank und im Speicher (AP12).
    /// Die Anzeige dazu baut <c>GridBuilder</c> im WPF-Projekt.
    /// </summary>
    public static class Rasterabgleich
    {
        /// <summary>
        /// Löscht, was außerhalb des Rasters liegt, legt an, was fehlt, und rechnet die Punkte jeder Zelle neu. Alles steht
        /// in einem Speichervorgang; scheitert er oder ist das Verkleinern gesperrt, bleibt das Spiel, wie es war.
        /// </summary>
        /// <param name="game">Das geladene Spiel; seine Listen werden an Ort und Stelle nachgezogen.</param>
        /// <returns>Köpfe und Zellen in Anzeigereihenfolge.</returns>
        /// <exception cref="GridShrinkBlockedException">In einer wegfallenden Zelle wurde schon gespielt.</exception>
        public static async Task<Rasterstand> ReconcileAsync(Game game)
        {
            ArgumentNullException.ThrowIfNull(game);

            // Bewusst ohne ConfigureAwait(false): die Listen des Spiels sind an die Oberfläche gebunden und dürfen nur
            // auf dem Thread des Aufrufers geändert werden.
            await SaveDifferenceAsync(game);

            var cellByPosition = game.GameGridCoordinates
                .GroupBy(c => (c.Y, c.X))
                .ToDictionary(g => g.Key, g => g.First());

            var cells = Positions(game).Select(p => cellByPosition[p]).ToList();

            foreach (var cell in cells)
            {
                cell.Game = game;
                cell.CalculateAndSetCurrentPoints();
            }

            return new Rasterstand(InOrder(game.Columns), InOrder(game.Rows), cells);
        }

        private static async Task SaveDifferenceAsync(Game game)
        {
            var surplusHeaders = game.Headers.Where(h => !IsInside(h, game)).ToList();
            var surplusCells = game.GameGridCoordinates.Where(c => !IsInside(c, game)).ToList();
            var newHeaders = MissingHeaders(game);
            var newCells = MissingCells(game);

            if (surplusHeaders.Count + surplusCells.Count + newHeaders.Count + newCells.Count == 0)
                return;

            using var ctrlCells = new GameGridCoordinatesController();
            using var ctrlHeaders = new HeadersController(ctrlCells);

            // Vor jeder Änderung: ein abgelehntes Verkleinern darf auch die Köpfe nicht mitnehmen.
            var played = await ctrlCells.CountPlayedAsync(surplusCells.Select(c => c.Id));

            if (played > 0)
                throw new GridShrinkBlockedException(played);

            await ctrlHeaders.DeleteExistingAsync(surplusHeaders.Select(h => h.Id));
            await ctrlCells.DeleteExistingAsync(surplusCells.Select(c => c.Id));

            foreach (var header in newHeaders)
                await ctrlHeaders.InsertAsync(header);

            foreach (var cell in newCells)
                await ctrlCells.InsertAsync(cell);

            // Der erste Aufruf schreibt alles; der zweite trägt nur noch Id und RowVersion der Köpfe zurück.
            await ctrlCells.SaveChangesAsync();
            await ctrlHeaders.SaveChangesAsync();

            game.Headers.RemoveAll(surplusHeaders.Contains);
            game.GameGridCoordinates.RemoveAll(surplusCells.Contains);

            // Die eigenen Objekte, nicht die verfolgten EF-Klone: ein Klon mit Game zöge den ganzen Graphen in die
            // Nachverfolgung (P9-2, P10-5).
            game.Headers.AddRange(newHeaders);
            game.GameGridCoordinates.AddRange(newCells);
        }

        private static bool IsInside(Header header, Game game) => header.HeaderType switch
        {
            HeaderType.Column => header.Index >= 1 && header.Index <= game.Width,
            HeaderType.Row => header.Index >= 1 && header.Index <= game.Height,
            _ => true,
        };

        private static bool IsInside(GameGridCoordinate cell, Game game)
            => cell.X >= 0 && cell.X < game.Width && cell.Y >= 0 && cell.Y < game.Height;

        private static IEnumerable<(int Y, int X)> Positions(Game game)
            => from y in Enumerable.Range(0, Math.Max(game.Height, 0))
               from x in Enumerable.Range(0, Math.Max(game.Width, 0))
               select (y, x);

        private static List<Header> MissingHeaders(Game game)
        {
            return [.. Missing(HeaderType.Column, game.Columns, game.Width), .. Missing(HeaderType.Row, game.Rows, game.Height)];

            IEnumerable<Header> Missing(HeaderType type, IEnumerable<Header> present, int count)
                => Enumerable.Range(1, Math.Max(count, 0))
                    .Except(present.Select(h => h.Index))
                    .Select(i => new Header { GameId = game.Id, HeaderType = type, Index = i, Designation = i.ToString() });
        }

        private static List<GameGridCoordinate> MissingCells(Game game)
            => Positions(game)
                .Except(game.GameGridCoordinates.Select(c => (c.Y, c.X)))
                .Select(p => new GameGridCoordinate { GameId = game.Id, Y = p.Y, X = p.X })
                .ToList();

        /// <summary>Je Nummer ein Kopf, aufsteigend - wie bisher der erste, falls eine Nummer doppelt steht.</summary>
        private static List<Header> InOrder(IEnumerable<Header> headers)
            => headers.DistinctBy(h => h.Index).OrderBy(h => h.Index).ToList();
    }

    /// <summary>Das abgeglichene Raster: Köpfe nach Nummer, Zellen zeilenweise von links nach rechts.</summary>
    public sealed record Rasterstand(
        IReadOnlyList<Header> Columns, IReadOnlyList<Header> Rows, IReadOnlyList<GameGridCoordinate> Cells);
}
