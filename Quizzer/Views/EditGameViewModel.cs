using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.ViewModels;
using Quizzer.Views.Base;
using Quizzer.Views.GameViews;
using Quizzer.Views.HelperViewModels;
using System.Windows.Input;

namespace Quizzer.Views
{
    /// <summary>
    /// Der Spielaufbau: lädt das Spiel, hält seine Grundeinstellungen und speichert. Raster, Punkte, Design, Teams und
    /// Sonderregeln sind eigene Klassen unter <c>Views/Spielaufbau</c>, angeschlossen in <c>EditGameViewModel.Teile.cs</c>.
    /// </summary>
    public partial class EditGameViewModel : ViewModelBase
    {
        private Game? Game { get; set; }

        /// <summary>Die Zellen des Spiels im Aufbau - für die Tests.</summary>
        internal List<GameGridCoordinate> Zellen => Game?.GameGridCoordinates ?? [];

        public async Task LoadModel(Guid gameId)
        {
            using var ctrl = new GamesController();

            if (gameId != Guid.Empty)
            {
                var dbgame = await ctrl.GetAsync(gameId);

                if (dbgame == null)
                    throw new Exception("No Game found");

                Game = dbgame;
            }
            else
            {
                // M9: der Gamemaster ist, wer das Spiel anlegt - er wird nicht mehr gewaehlt.
                // Am Server setzt der Push ihn ohnehin selbst; lokal steht er so gleich richtig.
                var game = new Game { ModeratorPlayerId = Session.CurrentModeratorId };

                // B15: ein deutscher Name, denn er steht in der Datenbank, bevor das Fenster aufgeht.
                if (string.IsNullOrEmpty(game.Designation))
                    game.Designation = "Neues Spiel";

                var inserted = await ctrl.InsertAsync(game);
                await ctrl.SaveChangesAsync();
                Game = inserted.Entity;
            }

            await Design.LadeAsync();
            await OnModelChangedAsync();
            Aenderung.MarkSaved();
        }

        /// <summary>
        /// Nur, was <see cref="LoadModel"/> nicht geholt hat. Das Raster steht schon: es hier noch einmal zu bauen, verdoppelte
        /// die Zeit bis zum fertigen Fenster (M75, FP4).
        /// </summary>
        protected override async Task OnloadAsync()
        {
            await Mitspieler.LadeAsync();
            Mitspieler.Aktualisiere();
        }

        /// <summary>
        /// Zieht die ganze Maske nach. Das Fenster steht schon, bevor das Spiel geladen ist: was hier nicht gemeldet wird,
        /// zeigt weiter die Vorgabe eines leeren Spiels.
        /// </summary>
        public async Task OnModelChangedAsync()
        {
            OnPropertyChanged(string.Empty);

            Punkte.Melde();
            Teams.Melde();
            Raster.Melde();
            Mitspieler.Aktualisiere();

            await Raster.BaueAsync();
        }

        public bool Restart
        {
            get => Game?.Restart ?? false;
            set
            {
                if (Game == null) return;

                Game.Restart = value;
                OnPropertyChanged();
            }
        }

        public string Designation
        {
            get => Game?.Designation ?? "";
            set
            {
                if (Game == null || Game.Designation == value) return;

                Game.Designation = value;
                OnPropertyChanged();
            }
        }

        /// <summary>Antwortzeit je Frage in Sekunden (M52), auf 0 bis 600 begrenzt; 0 heißt ohne Countdown.</summary>
        public int AnswerSeconds
        {
            get => Game?.AnswerSeconds ?? 0;
            set
            {
                if (Game == null) return;

                Game.AnswerSeconds = Math.Clamp(value, 0, Antwortzeit.MaxSeconds);
                OnPropertyChanged();
            }
        }

        /// <summary>Schalter „Kontostand darf unter 0 fallen" im Spielaufbau (M35 E2).</summary>
        public bool AllowNegativeScore
        {
            get => Game?.AllowNegativeScore ?? true;
            set
            {
                if (Game == null || Game.AllowNegativeScore == value) return;

                Game.AllowNegativeScore = value;
                OnPropertyChanged();
            }
        }

        public bool IsBuilding => Game?.State == GameState.Building;

        private AsyncRelayCommand? _cellClickCommand;
        public ICommand CellClickCommand => _cellClickCommand ??= new AsyncRelayCommand((p) => OnCellClickedAsync((GameGridCoordinateViewModel?)p));

        private async Task OnCellClickedAsync(GameGridCoordinateViewModel? cell)
        {
            if (cell == null || Game == null) return;

            var view = new QuestionSelectorView();

            var context = new QuestionSelectorViewModel();
            context.SetDependencys(Game, cell.Coordinate);
            view.DataContext = context;

            view.ShowDialog();

            if (cell.QuestionsId.HasValue && cell.QuestionsId != Guid.Empty)
            {
                using var ctrlQ = new QuestionBasesController();
                cell.Question = (await ctrlQ.GetAsync(cell.QuestionsId));
            }

            cell.RefreshFromModel();

            await SaveCoordinateAsync(cell.Coordinate);
        }

        /// <summary>Loescht alle Ergebnisse eines Spiels, setzt die Zellen und den Sprecherstand der Teams (M37 T5) zurueck.</summary>
        /// <returns><c>true</c>, wenn wirklich zurueckgesetzt wurde - nur dann loescht der Aufrufer den Neustart-Haken (2026-09-06).</returns>
        public static async Task<bool> ResetGameResultsAsync(Game game)
        {
            if (game == null) return false;

            if (!UserPrompt.Confirm(
                    $"Alle Ergebnisse dieses Spiels löschen: {game.Designation}?",
                    "Löschen bestätigen"))
            {
                return false;
            }

            using var ctrl = new QuestionResultsController();
            await ctrl.DeleteByGameIdAsync(game.Id);

            using var ctrlCoords = new GameGridCoordinatesController(ctrl);
            using var ctrlTeams = new GameTeamsController(ctrl);
            await ctrlCoords.UpdateIsDoneStateOfGame(game.Id, false);
            await ctrlCoords.UpdatePhaseOfGame(game.Id, 1);
            await ctrlTeams.ResetSpeakersAsync(game.Id);

            game.CalculateAndSetCurrentPoints();

            return true;
        }

        private AsyncRelayCommand? setToBuildingModeCommand;

        public ICommand SetToBuildingModeCommand => setToBuildingModeCommand ??= new AsyncRelayCommand(SetToBuildingModeAsync);

        private async Task SetToBuildingModeAsync(object? commandParameter)
        {
            if (Game == null) return;

            Game.State = GameState.Building;
            await VMSaveAsync();
            await LoadModel(Game.Id);
        }
    }
}
