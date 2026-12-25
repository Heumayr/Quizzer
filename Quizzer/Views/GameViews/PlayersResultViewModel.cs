using Quizzer.Base;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions.Teams;
using Quizzer.Logic.Controller.TypedControllers;
using Quizzer.Views.GameViews.Sub;
using Quizzer.Views.StaticRessources;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;
using System.Windows.Controls;
using System.Windows.Input;
using static LocalBuzzer.Service.Base.States.BuzzerKeySelector;

namespace Quizzer.Views.GameViews
{
    public partial class PlayersResultViewModel : ViewModelBase
    {
        private List<PlayerResultContext> playerResultContextList = new();
        private Player? currentBuzzerWinner;

        public List<QuestionResult> Results => PlayerResultContextList.Select(x => x.Result).ToList();

        public GameGridCoordinate? Coordinate { get; private set; }

        /// <summary>
        /// Wie viele Spielerkarten nebeneinander stehen. Hoechstens vier - der Rest bricht um.
        /// <para>
        /// Bis 2026-09-06 wurde durch die Zahl der Mitspieler geteilt: bei sechs Gaesten blieben
        /// je Karte rund 133 Bildpunkte, waehrend das Spielerbild allein 150 breit ist. Die
        /// Karten ueberzeichneten einander.
        /// </para>
        /// </summary>
        public int Columns => Math.Clamp(PlayerResultContextList.Count, 1, 4);

        /// <summary>Titel des Fensters, mit der Kurzbezeichnung der Frage.</summary>
        public string WindowTitle
        {
            get
            {
                var kurz = Coordinate?.QuestionBase?.DesignationShort;

                if (string.IsNullOrWhiteSpace(kurz))
                    kurz = Coordinate?.QuestionBase?.Designation;

                return string.IsNullOrWhiteSpace(kurz) ? "Bewerten" : $"Bewerten – {kurz}";
            }
        }

        public GamePlayerViewModel? GamePlayerViewModel { get; set; }

        public CurrentQuestionViewModel? CurrentQuestionViewModel { get; set; }

        public Player? CurrentBuzzerWinner
        {
            get => currentBuzzerWinner;
            set
            {
                currentBuzzerWinner = value;
                OnPropertyChanged();

                foreach (var context in PlayerResultContextList)
                {
                    context.CurrentBuzzerWinner = value;
                }

                GamePlayerViewModel?.CurrentBuzzerWinner = value;

                RefreshQuickRating();
            }
        }

        public List<PlayerResultContext> PlayerResultContextList
        {
            get => playerResultContextList;
            set
            {
                playerResultContextList = value;
                OnPropertyChanged();
                RefreshQuickRating();
            }
        }

        public ConcurrentDictionary<Guid, SelectionResult>? SelectionResultsDic
        {
            get => field;
            set
            {
                field = value;
                OnPropertyChanged();

                foreach (var ctx in PlayerResultContextList)
                {
                    SelectionResult? result = null;

                    value?.TryGetValue(ctx.Player.Id, out result);

                    ctx.SelectionResult = result;
                }
            }
        }

        public void SetSelectionResult(SelectionResult selectionResult)
        {
            if (selectionResult == null)
                return;

            var ctx = PlayerResultContextList.FirstOrDefault(ctx => ctx.Player.Id == selectionResult.PlayerId);

            if (ctx == null)
                return;

            ctx.SelectionResult = selectionResult;
        }

        public async Task SetCoordinateAsync(GameGridCoordinate coordinate)
        {
            if (coordinate == null) throw new ArgumentNullException(nameof(coordinate));
            if (coordinate.QuestionBaseId == null || coordinate.QuestionBaseId == Guid.Empty) throw new Exception("No question set to coordinate");

            var playersCount = coordinate.Game.Players.Count();

            if (playersCount == 0)
            {
                throw new Exception("No players loaded");
            }

            Coordinate = coordinate;

            using var ctrlResults = new QuestionResultsController();

            var results = await ctrlResults.GetAllResultsForCoordinate(Coordinate.Id) ?? new();

            // Ergebniszeilen von Spielern, die nicht (mehr) mitspielen, werden geraeumt statt
            // gezaehlt. Bis 2026-09-06 warf diese Stelle "Invalid results count", und die Zelle
            // war dauerhaft nicht mehr spielbar - es genuegte, waehrend eines Spiels einen Spieler
            // aus der Mannschaft zu nehmen, nachdem schon eine Zelle gespielt war.
            results = await RemoveResultsOfFormerPlayersAsync(ctrlResults, results);
            await StempleUngebuchteNeuAsync(ctrlResults, Coordinate.Game, results);

            var contextList = new List<PlayerResultContext>();
            foreach (var player in Coordinate.Game.Players)
            {
                var result = results.FirstOrDefault(r => r.PlayerId == player.Id);

                if (result == null)
                {
                    result = new()
                    {
                        PlayerId = player.Id,
                        GameId = Coordinate.GameId,
                        GameGridCoordinateId = Coordinate.Id,
                        QuestionBaseId = Coordinate.QuestionBaseId.Value,
                        // Stempel (F-M37-07): nur beim Anlegen - wer später umgesetzt wird, lässt diese Punkte beim alten Team.
                        GameTeamId = Teamzuordnung.TeamVon(Coordinate.Game, player.Id),
                    };

                    await ctrlResults.InsertAsync(result);
                    await ctrlResults.SaveChangesAsync();
                    results.Add(result);
                }

                result.Player = player;
                result.Game = Coordinate.Game;
                result.QuestionBase = Coordinate.QuestionBase!;
                result.GameGridCoordinate = Coordinate;

                var newContext = new PlayerResultContext()
                {
                    PlayersResultViewModel = this,
                    Player = player,
                    Result = result,
                    CurrentQuestionViewModel = CurrentQuestionViewModel ?? throw new Exception("CurrentQuestionViewModel not set"),
                };

                contextList.Add(newContext);
            }

            PlayerResultContextList = NachTeams(contextList);
            MerkeStandBeimOeffnen();
            OnPropertyChanged(nameof(Columns));
            OnPropertyChanged(nameof(WindowTitle));
        }

        /// <summary>
        /// Raeumt Ergebniszeilen weg, deren Spieler nicht mehr zur Mannschaft dieses Spiels
        /// gehoert, und gibt die verbleibenden zurueck.
        /// <para>
        /// Nur solche Zeilen: die Ergebnisse der aktuellen Mitspieler bleiben unberuehrt. Sonst
        /// kostete ein Oeffnen der Zelle die Punkte einer bereits gespielten Runde.
        /// </para>
        /// </summary>
        private async Task<List<QuestionResult>> RemoveResultsOfFormerPlayersAsync(
            QuestionResultsController ctrlResults, List<QuestionResult> results)
        {
            if (Coordinate == null || results.Count == 0)
                return results;

            var mannschaft = Coordinate.Game.Players.Select(p => p.Id).ToHashSet();
            var verwaist = results.Where(r => !mannschaft.Contains(r.PlayerId)).ToList();
            ehemalige = GebuchteImTeamspiel(verwaist); // R4-4
            verwaist = verwaist.Except(ehemalige).ToList();

            if (verwaist.Count == 0)
                return results;

            foreach (var zeile in verwaist)
                await ctrlResults.DeleteAsync(zeile.Id);

            await ctrlResults.SaveChangesAsync();

            return results.Where(r => mannschaft.Contains(r.PlayerId)).ToList();
        }

        public override async Task VMSaveAsync() => await TrySaveAsync();

        /// <summary>
        /// Schreibt die Punktevergabe und sagt, ob es gelungen ist.
        /// <para>
        /// Der Rueckgabewert ist der Grund fuer diese Methode: bis 2026-09-06 verschluckte der
        /// Fangblock jeden Schreibfehler, und der Aufrufer schloss das Fenster trotzdem. Die Zelle
        /// wurde danach in einem zweiten, erfolgreichen Schreibvorgang auf erledigt gesetzt - die
        /// Punkte fehlten, die Zelle war dunkel, und aus der Oberflaeche gab es keinen Weg zurueck.
        /// </para>
        /// </summary>
        private async Task<bool> SpeichereAsync()
        {
            try
            {
                using var ctrl = new QuestionResultsController();
                foreach (var ctx in PlayerResultContextList)
                {
                    ctx.SchreibeBestwerte(DateTimeOffset.Now);
                    ctx.SetManipulationToResult();

                    await ctrl.UpsertAsync(ctx.Result);
                }

                await ctrl.SaveChangesAsync();
                MerkeGespeicherteHaekchen(); // P10-1

                foreach (var ctx in PlayerResultContextList)
                {
                    ctx.RefreshUIOnModelSave();
                }

                CurrentQuestionViewModel?.Minispielsteuerung.NachBuchung(); // R4-1
                return true;
            }
            catch (Exception ex)
            {
                // Der Fang bleibt: ohne ihn faellt der Fehler in eine async-void-Behandlung und
                // reisst die Anwendung mit. Neu ist nur, dass der Aufrufer davon erfaehrt.
                ExceptionManager.HandleException(ex);
                return false;
            }
        }

        protected override async Task OnloadAsync()
        {
        }

        private AsyncRelayCommand? saveCommand;
        public ICommand SaveCommand => saveCommand ??= new AsyncRelayCommand(SaveAsync);

        private async Task SaveAsync(object? commandParameter)
        {
            await VMSaveAsync();
        }

        private AsyncRelayCommand? saveAndCloseCommand;
        public ICommand SaveAndCloseCommand => saveAndCloseCommand ??= new AsyncRelayCommand(SaveAndCloseAsync);

        private async Task SaveAndCloseAsync(object? commandParameter)
        {
            // Nur schliessen, wenn die Punkte auch geschrieben sind - sonst waeren sie weg, und
            // der Spielleiter haette keine Gelegenheit mehr, es erneut zu versuchen.
            if (await TrySaveAsync())
                Window?.Close();
        }

        /// <summary>
        /// Ob eine Bewertung gesetzt, aber noch nicht geschrieben ist - auch das Häkchen „Richtig beantwortet“ allein (P10-1).
        /// Ein „eigener Wert" von 0 zählt nicht - er änderte nichts außer dem Korrekturzähler.
        /// </summary>
        public bool HatOffeneBewertungen => PlayerResultContextList.Any(c =>
            c.Suggestion is PlayerResultContext.ScoreSuggestion.Right or PlayerResultContext.ScoreSuggestion.Wrong
            || (c.Suggestion == PlayerResultContext.ScoreSuggestion.Correction && c.CurrentScoreManipulation != 0)
            || c.HaekchenOffen);

        /// <summary>
        /// Schreibt beim Schließen, was gesetzt, aber nicht gespeichert ist (2026-10-22, Nutzerwunsch
        /// „live speichern des spielstandes").
        /// <para>
        /// Bis hierher galt eine Bewertung erst mit „Speichern". Wer das Ergebnisfenster schloss -
        /// oder das Fragefenster, das es mitnimmt -, verlor sie still. <b>Sofort bei jedem Klick</b>
        /// zu schreiben ginge nicht: die Bewertung wird beim Speichern <i>aufaddiert</i>
        /// (<c>SetManipulationToResult</c>), und „richtig", dann „doch falsch" ergäbe beides.
        /// Beim Schließen steht fest, was gemeint war.
        /// </para>
        /// </summary>
        protected override async Task OnClosed()
        {
            await laufendesSpeichern; // P10-6: ein laufendes Speichern zu Ende, statt ein zweites daneben

            if (HatOffeneBewertungen)
                await TrySaveAsync();

            await base.OnClosed();
        }

        public bool IsDoneAndShowFinishState { get; private set; }

        private AsyncRelayCommand? saveIsDoneFinishStateCommand;
        public ICommand SaveIsDoneFinishStateCommand => saveIsDoneFinishStateCommand ??= new AsyncRelayCommand(p => LaufendesAbschliessen = SaveIsDoneFinishStateAsync(p));

        private async Task SaveIsDoneFinishStateAsync(object? commandParameter)
        {
            // Die Zelle darf erst als erledigt gelten, wenn die Punkte in der Datenbank stehen.
            // Andernfalls bleibt das Fenster offen und ein zweiter Versuch ist moeglich - er
            // vergibt nichts doppelt, weil die Bewertungen bereits im Ergebnis stehen.
            if (!await TrySaveAsync())
                return;

            IsDoneAndShowFinishState = true;

            Window?.Close();
        }
    }
}
