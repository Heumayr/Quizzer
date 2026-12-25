using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Raster;
using Quizzer.ViewModels;

namespace Quizzer.Views.HelperViewModels
{
    public static class GridBuilder
    {
        public class GameGridVMs
        {
            public List<GameGridCoordinateViewModel> CellVMs { get; set; } = new();
            public List<HeaderEntryViewModel> ColumnHeaderVMs { get; set; } = new();
            public List<HeaderEntryViewModel> RowHeaderVMs { get; set; } = new();
        }

        /// <summary>
        /// Gleicht das Raster des Spiels ab (<see cref="Rasterabgleich"/>, schreibt in die Datenbank) und baut die
        /// Anzeige-Modelle dazu.
        /// </summary>
        public static async Task<GameGridVMs> RebuildCells(Game game, CellView cellView, bool lockHeader = false)
        {
            if (game == null) return new GameGridVMs();

            var stand = await Rasterabgleich.ReconcileAsync(game);

            var result = new GameGridVMs
            {
                ColumnHeaderVMs = stand.Columns.Select(h => new HeaderEntryViewModel(h, isColumnHeader: true, lockHeader)).ToList(),
                RowHeaderVMs = stand.Rows.Select(h => new HeaderEntryViewModel(h, isColumnHeader: false, lockHeader)).ToList(),
            };

            result.CellVMs = stand.Cells
                .Select(cell => new GameGridCoordinateViewModel(cell)
                {
                    CellView = cellView,
                    ColumnHeader = result.ColumnHeaderVMs[cell.X],
                    RowHeader = result.RowHeaderVMs[cell.Y],
                })
                .ToList();

            return result;
        }
    }
}
