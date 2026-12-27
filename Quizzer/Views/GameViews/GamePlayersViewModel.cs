using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Teams;
using Quizzer.Logic.Controller.TypedControllers;
using System.Collections.ObjectModel;
using System.Windows.Input;

namespace Quizzer.Views.GameViews
{
    /// <summary>
    /// „Wer spielt mit?" - direkt vor dem Start (M9: „spieler werden beim start dazu geholt bzw
    /// gesetzt"). Vorbelegt mit den Mitspielern des letzten Starts; Gaeste ohne Konto lassen sich
    /// hier anlegen. Der Gamemaster steht nicht zur Wahl - er leitet.
    /// </summary>
    public sealed class GamePlayersViewModel : ViewModelBase
    {
        public sealed class Choice : ViewCommonBase, System.ComponentModel.INotifyPropertyChanged
        {
            private bool isChecked;

            public Choice(Player player, bool isChecked, bool hasResults)
            {
                Player = player;
                this.isChecked = isChecked;
                HasResults = hasResults;
            }

            public Player Player { get; }

            public string Name => Player.CalculatedDisplayName;

            public bool HasResults { get; }

            public bool IsChecked
            {
                get => isChecked;
                set { isChecked = value; OnPropertyChanged(); }
            }
        }

        private Game? game;
        private string newGuestName = string.Empty;
        private string message = string.Empty;

        public GamePlayersViewModel()
        {
            Bekannt = new Mitspieler.BekannteFragen(Choices);
            Choices.CollectionChanged += (_, e) =>
            {
                foreach (var wahl in e.NewItems?.OfType<Choice>() ?? [])
                    Bekannt.Beobachte(wahl);
            };
        }

        public Guid GameId { get; set; }

        public bool Confirmed { get; private set; }

        public ObservableCollection<Choice> Choices { get; } = new();

        public string GameName => game?.Designation ?? string.Empty;

        public string GameMasterName { get; private set; } = string.Empty;

        /// <summary>Welche Fragen des Spiels jemand von den Angehakten schon kennt (M82).</summary>
        public Mitspieler.BekannteFragen Bekannt { get; }

        /// <summary>Was eine falsche Antwort kostet - beim Start zu wählen.</summary>
        public Sperre.Moduswahl Moduswahl { get; } = new();

        public string NewGuestName
        {
            get => newGuestName;
            set { newGuestName = value; OnPropertyChanged(); }
        }

        public string Message
        {
            get => message;
            private set { message = value; OnPropertyChanged(); }
        }

        protected override async Task OnloadAsync()
        {
            using var games = new GamesController();
            game = await games.GetAsync(GameId);

            if (game == null)
            {
                Message = "Das Spiel wurde nicht gefunden.";
                return;
            }

            // Ein Spiel aus der Zeit vor M9 hat womoeglich keinen Gamemaster - dann leitet, wer es startet.
            if ((game.ModeratorPlayerId == null || game.ModeratorPlayerId == Guid.Empty) && Session.CurrentModeratorId is { } me)
            {
                game.ModeratorPlayerId = me;
                await games.UpdateAsync(game);
                await games.SaveChangesAsync();
            }

            using var players = new PlayersController();
            var all = await players.GetAllAsync();

            var seated = game.PlayerXGames.Select(x => x.PlayerId).ToHashSet();
            // Nur gebuchte Zeilen sind Punkte - eine leere entsteht schon beim Öffnen einer Zelle (M37 P8, P6-4).
            var withResults = game.QuestionResults.Where(r => !Teamwertung.OhneBuchung(r)).Select(r => r.PlayerId).ToHashSet();

            GameMasterName = all.FirstOrDefault(p => p.Id == game.ModeratorPlayerId)?.CalculatedDisplayName ?? "(niemand)";

            Choices.Clear();
            foreach (var player in all.Where(p => p.Id != game.ModeratorPlayerId).OrderBy(p => p.CalculatedDisplayName, StringComparer.CurrentCultureIgnoreCase))
                Choices.Add(new Choice(player, seated.Contains(player.Id), withResults.Contains(player.Id)));

            Moduswahl.Lade(game);
            await Bekannt.LadeAsync(game);

            OnPropertyChanged(nameof(GameName));
            OnPropertyChanged(nameof(GameMasterName));
        }

        public override Task VMSaveAsync() => Task.CompletedTask;

        private AsyncRelayCommand? addGuestCommand;

        /// <summary>Ein Gast ohne Konto - er bekommt eines, wenn der Admin es spaeter fuer ihn anlegt.</summary>
        public ICommand AddGuestCommand => addGuestCommand ??= new AsyncRelayCommand(async _ =>
        {
            var name = NewGuestName.Trim();
            if (name.Length == 0)
            {
                Message = "Erst einen Namen für den Gast eingeben.";
                return;
            }

            if (Choices.Any(c => string.Equals(c.Name, name, StringComparison.CurrentCultureIgnoreCase)))
            {
                Message = $"„{name}“ gibt es schon - einfach den Haken setzen.";
                return;
            }

            using var players = new PlayersController();
            var inserted = await players.InsertAsync(new Player { Designation = name, DisplayName = name, IsModerator = false });
            await players.SaveChangesAsync();

            Choices.Add(new Choice(inserted.Entity, true, false));
            NewGuestName = string.Empty;
            Message = $"Gast „{name}“ angelegt und dabei.";
        });

        private AsyncRelayCommand? confirmCommand;

        public ICommand ConfirmCommand => confirmCommand ??= new AsyncRelayCommand(async _ =>
        {
            if (game == null)
                return;

            var chosen = Choices.Where(c => c.IsChecked).Select(c => c.Player.Id).ToHashSet();

            if (chosen.Count == 0)
            {
                Message = "Mindestens ein Mitspieler muss dabei sein.";
                return;
            }

            if (Moduswahl.Gewaehlt is not { } modus)
            {
                Message = "Bitte wählen, was eine falsche Antwort kostet.";
                return;
            }

            var leaving = game.PlayerXGames.Where(x => !chosen.Contains(x.PlayerId)).ToList();
            var leavingWithPoints = Choices.Where(c => c.HasResults && leaving.Any(l => l.PlayerId == c.Player.Id)).Select(c => c.Name).ToList();

            if (leavingWithPoints.Count > 0
                && !UserPrompt.Confirm(
                    $"{string.Join(", ", leavingWithPoints)} hat in diesem Spiel schon Punkte. "
                    // Im Teamspiel bleiben gebuchte Zeilen beim Team ihres Stempels (M37 P4, R4-4; P6, P4-1).
                    + (game.IsTeamGame
                        ? "Ohne Haken bleiben die schon gebuchten Punkte beim Team – es kommen nur keine neuen dazu."
                        : "Ohne Haken fällt das aus der Wertung heraus.")
                    + Environment.NewLine + Environment.NewLine + "Trotzdem ohne sie spielen?",
                    "Mitspieler"))
                return;

            using var seats = new PlayerXGamesController();

            foreach (var seat in leaving)
                await seats.DeleteAsync(seat.Id);

            var seated = game.PlayerXGames.Select(x => x.PlayerId).ToHashSet();
            foreach (var playerId in chosen.Where(id => !seated.Contains(id)))
                await seats.InsertAsync(new PlayerXGame { GameId = game.Id, PlayerId = playerId });

            await seats.SaveChangesAsync();
            await Sperre.Moduswahl.SpeichereAsync(game.Id, modus);

            Confirmed = true;
            Window?.Close();
        });

        private RelayCommand? cancelCommand;

        public ICommand CancelCommand => cancelCommand ??= new RelayCommand(_ =>
        {
            Confirmed = false;
            Window?.Close();
        });
    }
}
