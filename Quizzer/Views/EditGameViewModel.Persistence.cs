using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Views.Spielaufbau;
using System.Windows.Input;

namespace Quizzer.Views
{
    /// <summary>
    /// Alles, was der Spieleditor in die Datenbank schreibt.
    /// <para>
    /// Eigene Teildatei, weil <c>EditGameViewModel.cs</c> ueber der Groessen-Obergrenze liegt
    /// und durch eine Aenderung nicht laenger werden darf (standards-allgemein.md §5). Der
    /// Weg ist derselbe wie bei <c>CurrentQuestionViewModel</c>: Teildatei nach Thema.
    /// </para>
    /// </summary>
    public partial class EditGameViewModel
    {
        /// <summary>
        /// Schreibt eine einzelne Zelle samt ihrer Punkte.
        /// <para>
        /// Die Punkte sind gespeicherte Spalten. Bis 2026-09-06 blieb die Zuweisung einer Frage
        /// nur im Speicher stehen: die Kachel zeigte sofort "600 / −165 Punkte", in der Datenbank
        /// stand weiterhin die Null, und wer das Fenster ohne "Speichern" schloss, spielte die
        /// Frage spaeter fuer null Punkte. In der Spieldatenbank stehen deshalb fuenf von sechs
        /// belegten Zellen eines Spiels auf null.
        /// </para>
        /// </summary>
        private async Task SaveCoordinateAsync(GameGridCoordinate? coordinate)
        {
            if (coordinate == null || Game == null)
                return;

            Sonderregelverteilung.Bereinige([coordinate]);

            await Raster.SpeichereZellenAsync([coordinate]);
        }

        private AsyncRelayCommand? saveCommand;

        public ICommand SaveCommand => saveCommand ??= new AsyncRelayCommand(SaveAsync);

        private async Task SaveAsync(object? commandParameter)
        {
            await VMSaveAsync();
        }

        /// <summary>
        /// Schreibt Spiel, Kopfzeilen und Zellen in <b>einem</b> Vorgang.
        /// <para>
        /// Bis 2026-09-06 waren es drei getrennte: scheiterte der dritte, war der erste schon
        /// festgeschrieben, und zurueck kam ein Spiel mit neuer Bezeichnung, aber altem Raster.
        /// Der verkettende Konstruktor <c>ControllerBase(other)</c> teilt den DataContext, eine
        /// einzige Sicherung schreibt alles. Gemessen in
        /// <c>SharedContextTransactionUnitTests</c> - samt der Gegenrichtung, dass es ohne
        /// Verkettung wirklich auseinanderfaellt.
        /// </para>
        /// <para>
        /// Die Zellpunkte werden vorher neu gerechnet: wer die Faktoren aendert und speichert,
        /// erwartet, dass die neuen Werte in der Datenbank stehen. Gespielte Zellen bleiben
        /// unberuehrt, darum kuemmert sich <c>CalculateAndSetCurrentPoints</c> selbst.
        /// </para>
        /// </summary>
        public override async Task VMSaveAsync()
        {
            if (Game == null) return;

            Sonderregelverteilung.Bereinige(Game.GameGridCoordinates);

            if (!Punkte.TraegtOderMeldet())
                return;

            await Raster.GesperrtAsync(async () =>
            {
                Game.CalculateAndSetCurrentPoints();

                using var ctrlGames = new GamesController();
                using var ctrlHeader = new HeadersController(ctrlGames);
                using var ctrlCells = new GameGridCoordinatesController(ctrlGames);

                await ctrlGames.UpsertAsync(Game);
                await ctrlHeader.UpsertAsync(Game.Headers);
                await ctrlCells.UpsertAsync(Game.GameGridCoordinates);

                await ctrlGames.SaveChangesAsync();
            });

            Aenderung.MarkSaved();
        }

        private AsyncRelayCommand? resetGameBuildCommand;

        public ICommand ResetGameBuildCommand =>
            resetGameBuildCommand ??= new AsyncRelayCommand(ResetGameBuildAsync, _ => IsBuilding);

        /// <summary>
        /// Räumt den Spielaufbau leer - Ergebnisse, Zellen, Zuordnungen, Kopfzeilen.
        /// <para>
        /// <b>B26.</b> Bis hierher lief das als einziger Schreibweg des Spieleditors <b>ohne</b>
        /// die Sperre, die der Rasteraufbau und beide Speicherwege nehmen. Der Fall galt
        /// als unerreichbar, weil die Rückfrage den 200-ms-Anlauf des Rasteraufbaus längst
        /// überdauert - genau so eine Begründung hielt aber schon einmal, bis ein Spiel sich
        /// nicht mehr öffnen ließ.
        /// </para>
        /// <para>
        /// <b>Gefragt wird vor der Sperre, nicht darin.</b> Ein modales Fenster hinter einem
        /// genommenen Riegel hielte den Rasteraufbau so lange auf, wie der Spielleiter zum Lesen
        /// braucht.
        /// </para>
        /// </summary>
        private async Task ResetGameBuildAsync(object? commandParameter)
        {
            if (Game == null)
                return;

            if (!UserPrompt.Confirm(
                    "Spielaufbau wirklich zurücksetzen? Damit werden alle zugewiesenen Fragen "
                    + "und Spieler samt Ergebnissen und Jokern aus dem Spiel entfernt. "
                    + "Die Teams bleiben mit Namen und Farbe stehen."
                    + (HasUnsavedChanges ? " Einstellungen und Überschriften, die noch nicht gespeichert sind, gehen dabei verloren." : string.Empty),
                    "Zurücksetzen bestätigen"))
            {
                return;
            }

            // V19: Joker vor den Zellen, alles in einer Klammer - vorher scheiterte es an einem
            // eingelösten Joker, nachdem die Ergebnisse schon weg waren.
            await Raster.GesperrtAsync(async () =>
            {
                Game.State = GameState.Building;

                using var ctrlGame = new GamesController();
                await ctrlGame.ResetBuildAsync(Game.Id);
                await ctrlGame.SaveChangesAsync();
            });

            // Das Neuladen baut das Raster neu auf und SCHREIBT dabei (Rasterabgleich legt
            // Kopfzeilen und Zellen an) - es gehoert deshalb ebenfalls unter die Sperre.
            // Ein zweiter Aufruf statt eines erweiterten: SemaphoreSlim ist nicht
            // wiedereintrittsfaehig, ein Guard im Guard verklemmte sich selbst.
            await Raster.GesperrtAsync(() => LoadModel(Game.Id));
        }

        private AsyncRelayCommand? saveAndCloseCommand;
        public ICommand SaveAndCloseCommand => saveAndCloseCommand ??= new AsyncRelayCommand(SaveAndCloseAsync);

        private async Task SaveAndCloseAsync(object? param)
        {
            await SaveAsync(param);

            // Abgewiesen (Punkteformel): offen bleiben, der Grund steht schon in der Meldung.
            if (!HasUnsavedChanges)
                Window?.Close();
        }
    }
}
