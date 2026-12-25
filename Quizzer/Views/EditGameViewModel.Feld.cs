using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Server;
using Quizzer.Views.HelperViewModels;
using Quizzer.Views.Spielaufbau;
using System.Windows;
using System.Windows.Input;

namespace Quizzer.Views
{
    /// <summary>
    /// Anschluss des Spielfelds an die Klassen unter <c>Views/Spielaufbau</c> (M51): Maus, Prüfliste, KI-Lücken. Sie sehen
    /// vom Fenster nur <see cref="ISpielaufbauFenster"/>.
    /// </summary>
    public partial class EditGameViewModel : ISpielaufbauFenster
    {
        public SpielfeldBearbeitung Feld => field ??= new SpielfeldBearbeitung(this);

        public PrueflisteViewModel Pruefliste => field ??= new PrueflisteViewModel(this);

        /// <summary>Nur mit Server: die KI ist dort eingerichtet.</summary>
        public Visibility KiLueckenVisibility => ServerSession.IsActive && !ServerSession.IsOffline ? Visibility.Visible : Visibility.Collapsed;

        public ICommand KiLueckenCommand => field ??= new RelayCommand(_ => KiLueckenView.ShowFor(this), _ => IsBuilding);

        Game? ISpielaufbauFenster.Spiel => Game;

        Task ISpielaufbauFenster.RunLockedAsync(Func<Task> work) => RunGuardedAsync(work);

        public async Task RebuildCellsAsync()
        {
            if (Game == null) return;

            GameGridVMs = await GridBuilder.RebuildCells(Game, CellView.Build, Game.State != GameState.Building);
            Pruefliste.Watch(GameGridVMs);
            await Pruefliste.RefreshAsync();
        }

        public async Task SaveCellsAsync(IReadOnlyCollection<GameGridCoordinate> cells)
        {
            if (Game == null || cells.Count == 0)
                return;

            await RunGuardedAsync(async () =>
            {
                foreach (var cell in cells)
                {
                    cell.Game = Game;
                    cell.CalculateAndSetCurrentPoints();
                }

                using var ctrl = new GameGridCoordinatesController();
                await ctrl.UpsertAsync(cells);
                await ctrl.SaveChangesAsync();
            });

            await RefreshCellsAsync();
        }

        public Task RefreshCellsAsync()
        {
            foreach (var cell in GameGridVMs.CellVMs)
                cell.RefreshFromModel();

            return Pruefliste.RefreshAsync();
        }

        Task ISpielaufbauFenster.OpenCellAsync(GameGridCoordinate cell)
            => OnCellClickedAsync(GameGridVMs.CellVMs.FirstOrDefault(c => ReferenceEquals(c.Coordinate, cell)));
    }
}
