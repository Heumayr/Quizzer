using Quizzer.Base;

using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Views.Demospiele;
using Quizzer.Views.GameViews;
using Quizzer.Views.StaticRessources;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;

namespace Quizzer.Views
{
    public partial class GamesViewModel : ViewModelBase
    {
        private readonly Verwaltungsliste<Game> liste = new(nameof(Game.Designation));

        public ICollectionView GamesView => liste.Ansicht;

        public DemospieleAnlage Demospiele => field ??= new DemospieleAnlage(OnloadAsync);

        public ObservableCollection<Game> Games
        {
            get => liste.Eintraege;
            set => liste.Zeige(value);
        }

        public override Task VMSaveAsync()
        {
            return Task.CompletedTask;
        }

        //private AsyncRelayCommand? saveCommand;
        //public ICommand SaveCommand => saveCommand ??= new AsyncRelayCommand(SaveCommandAsync);

        //private async Task SaveCommandAsync(object? param)
        //{
        //    await VMSaveAsync();
        //}

        protected override async Task OnloadAsync()
        {
            using var ctrl = new GamesController();
            var spiele = await ctrl.GetAllAsync();
            var uebersicht = await ctrl.UebersichtJeSpielAsync();

            foreach (var spiel in spiele)
                spiel.Uebersicht = uebersicht.GetValueOrDefault(spiel.Id, DataModels.Anzeige.SpielUebersicht.Leer);

            liste.Zeige(spiele);

            geladen = true;
            OnPropertyChanged(nameof(LeerVisibility));
        }

        private bool geladen;

        /// <summary>„So geht es los“ statt eines leeren Rasters (M82). Erst nach dem Laden - vorher weiß die Liste noch nichts.</summary>
        public Visibility LeerVisibility => geladen && Games.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        public ObservableCollection<Game> SelectedGames => liste.Auswahl;

        private AsyncRelayCommand? openGameCommand;
        /// <summary>
        /// Der Doppelklick auf eine Zeile - er <b>startet</b> das Spiel.
        /// <para>
        /// <b>Nutzerentscheidung vom 2026-09-06:</b> „doppelklick auf spiel startet ... links
        /// daneben ein button für edit ... also nicht mit doppelklick in den edit". Vorher fuehrte
        /// er in den Spielaufbau - der haeufigere Griff am Quizabend ist aber das Starten.
        /// </para>
        /// </summary>
        public ICommand OpenGameCommand => openGameCommand ??= new AsyncRelayCommand(StartGameAsync);

        private AsyncRelayCommand? editGameCommand;

        /// <summary>Der Knopf in der Zeile - er fuehrt in den Spielaufbau.</summary>
        public ICommand EditGameCommand => editGameCommand ??= new AsyncRelayCommand(EditGameFromRowAsync);

        private async Task EditGameFromRowAsync(object? model)
        {
            var game = WelchesSpiel(model);

            if (game == null)
                return;

            await EditGameAsync(game);
        }

        /// <summary>
        /// Auf welches Spiel sich ein Befehl bezieht: die hereingereichte Zeile, sonst die
        /// Auswahl.
        /// <para>
        /// Beide Wege kommen vor - der Doppelklick und der Knopf in der Zeile reichen die Zeile
        /// herein, die Knoepfe links tun es nicht. Wer den Parameter ignoriert, trifft beim
        /// Doppelklick auf eine nicht ausgewaehlte Zeile das falsche Spiel.
        /// </para>
        /// </summary>
        internal Game? WelchesSpiel(object? commandParameter)
            => commandParameter as Game ?? SelectedGames.FirstOrDefault();

        private AsyncRelayCommand? addGameCommand;
        public ICommand AddGameCommand => addGameCommand ??= new AsyncRelayCommand((p) => EditGameAsync(new Game()));

        /// <summary>
        /// Im Servermodus darf nur der Gamemaster sein Spiel starten oder umbauen. Wer nur
        /// mitspielt, sieht es in der Liste - und bekaeme sonst jeden Spielzug vom Server
        /// abgewiesen, ohne es zu merken (Durchsicht 2026-10-21, Fund 6).
        /// </summary>
        internal static bool DarfLeiten(Game game)
        {
            if (!Server.ServerSession.IsActive || Server.ServerSession.IsAdmin)
                return true;

            if (game.ModeratorPlayerId == null || game.ModeratorPlayerId == Guid.Empty || game.ModeratorPlayerId == DataModels.Session.CurrentModeratorId)
                return true;

            UserPrompt.Inform(
                "Dieses Spiel leitet jemand anderes. Du siehst es, weil du mitspielst - "
                + "starten und ändern kann es nur der Gamemaster.",
                "Spiel");
            return false;
        }

        private async Task EditGameAsync(Game game)
        {
            if (game.Id != Guid.Empty && !DarfLeiten(game))
                return;

            try
            {
                var window = new EditGameView();

                if (window.DataContext is EditGameViewModel vm)
                {
                    await vm.LoadModel(game.Id);
                    this.Window?.Hide();
                    window.Closed += OnClosed;
                    window.ShowDialog();

                    await OnloadAsync();
                }
                else
                {
                    throw new InvalidOperationException("DataContext is not of type EditGameViewModel");
                }
            }
            catch (Exception)
            {
                this.Window?.Show();
                addGameCommand?.RaiseCanExecuteChanged();
                openGameCommand?.RaiseCanExecuteChanged();
                throw;
            }
            finally
            {
            }
        }

        private void OnClosed(object? sender, EventArgs e)
        {
            this.Window?.Show();
            addGameCommand?.RaiseCanExecuteChanged();
            openGameCommand?.RaiseCanExecuteChanged();
        }

        public void OnDatagridSourceChanged()
        {
            CollectionViewSource.GetDefaultView(Games)?.Refresh();
        }

        private AsyncRelayCommand? removeGameCommand;

        public ICommand RemoveGameCommand => removeGameCommand ??= new AsyncRelayCommand(RemoveGameAsync, _ => SelectedGames.Count > 0);

        private async Task RemoveGameAsync(object? commandParameter)
        {
            if (SelectedGames == null || SelectedGames.Count == 0)
            {
                return;
            }

            var toRemove = new List<Game>(SelectedGames);

            if (!await BestaetigeEntfernenAsync(toRemove))
                return;

            using var ctrl = new GamesController();
            foreach (var game in toRemove)
            {
                await ctrl.DeleteAsync(game.Id);
            }

            await ctrl.SaveChangesAsync();
            await OnloadAsync();
        }

        /// <summary>
        /// Fragt nach und beziffert dabei, was mit dem Spiel verschwindet.
        /// <para>
        /// <b>Bis 2026-09-06 stand hier nur „Die ausgewählten Spiele wirklich entfernen?"</b> -
        /// nicht einmal, welche. Mit dem Spiel geht aber der <b>gesamte Punktestand des Abends</b>:
        /// <c>GamesController.BeforeActionAsync</c> räumt Ergebnisse, Zellen, Kopfzeilen und
        /// Zuordnungen selbst weg, weil die Fremdschlüssel auf NO ACTION stehen. Es gibt keinen
        /// Weg zurück.
        /// </para>
        /// <para>
        /// Dieselbe Bezifferung gibt es beim Entfernen eines Mitspielers und einer Frage; das
        /// Spiel war der dritte und letzte unbezifferte Weg.
        /// </para>
        /// </summary>
        private static async Task<bool> BestaetigeEntfernenAsync(List<Game> toRemove)
        {
            int ergebnisse;
            int joker;

            using (var ctrl = new QuestionResultsController())
            using (var ctrlJoker = new PlayerJokersController(ctrl))
            {
                ergebnisse = await ctrl.CountResultsOfGamesAsync(toRemove.Select(g => g.Id));
                joker = await ctrlJoker.CountOfGamesAsync(toRemove.Select(g => g.Id));
            }

            var namen = string.Join(", ", toRemove.Select(g => g.Designation));

            var frage = $"{namen} entfernen?";

            if (ergebnisse > 0)
            {
                var zeilen = ergebnisse == 1 ? "1 Ergebniszeile" : $"{ergebnisse} Ergebniszeilen";

                // V12: die Joker gehen mit (GamesController.BeforeActionAsync) - genannt wie die Ergebnisse.
                frage += Environment.NewLine + Environment.NewLine
                       + $"Dabei geht der gesamte Punktestand dieses Abends verloren: {zeilen}"
                       + (joker > 0 ? $" und {joker} Joker" : string.Empty) + ", "
                       + "dazu das Spielfeld und die Zuordnung der Mitspieler. Das lässt sich "
                       + "nicht rückgängig machen.";
            }
            else if (joker > 0)
            {
                frage += Environment.NewLine + Environment.NewLine
                       + $"Dabei gehen {joker} vergebene Joker verloren. Das lässt sich nicht rückgängig machen.";
            }

            return UserPrompt.Confirm(frage, "Spiel entfernen");
        }

        private AsyncRelayCommand? startGameCommand;
        public ICommand StartGameCommand => startGameCommand ??= new AsyncRelayCommand(StartGameAsync, p => WelchesSpiel(p) != null);

        /// <summary>
        /// Startet ein Spiel. Der Doppelklick reicht die Zeile herein, der Knopf links nicht -
        /// dann gilt die Auswahl.
        /// </summary>
        private async Task StartGameAsync(object? commandParameter)
        {
            var game = WelchesSpiel(commandParameter);

            if (game == null || game.Id == Guid.Empty) return;

            if (!DarfLeiten(game))
                return;

            // M9: die Mitspieler werden beim Start geholt. Abbrechen heisst: nicht starten.
            if (!GamePlayersView.Ask(game.Id))
                return;

            await TeamsZuteilenWennNoetigAsync(game.Id);

            try
            {
                this.Window?.Hide();

                var gameView = new GameMasterView();
                var gameContext = new GameMasterViewModel();
                gameView.DataContext = gameContext;

                var loadedGame = await gameContext.LoadModel(game.Id);

                if (loadedGame == null)
                {
                    this.Window?.Show();
                    return;
                }

                gameView.Closed += async (_, __) => await ZurueckZurListeAsync();

                gameView.Show();
            }
            catch (Exception)
            {
                this.Window?.Show();
                throw;
            }
            finally
            {
            }
        }

        /// <summary>Nach dem Spielfenster: der Stand („läuft, 3 von 12 gespielt") und die Mitspieler waren sonst noch die von vorher (M82).</summary>
        internal async Task ZurueckZurListeAsync()
        {
            Window?.Show();

            try
            {
                await OnloadAsync();
            }
            catch (Exception ex)
            {
                ExceptionManager.HandleException(ex);
            }
        }
    }
}