using Microsoft.EntityFrameworkCore;
using Quizzer.DataModels.Anzeige;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using System;
using System.Collections.Generic;
using System.Text;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory;

namespace Quizzer.Logic.Controller.TypedControllers
{
    public class GamesController : GenericController<Game>
    {
        public GamesController()
        {
        }

        public GamesController(ControllerBase other) : base(other)
        {
        }

        /// <summary>
        /// Liefert je Person die Bezeichnungen der Spiele, die sie leitet - eine Abfrage für alle (AP18). Wer keines leitet, fehlt.
        /// <para>
        /// Gebraucht wird das vor dem Loeschen eines Mitspielers: <c>Game.ModeratorPlayerId</c>
        /// steht auf NO ACTION (Migration <c>20260414180046_Moderator</c> legt den
        /// Fremdschluessel ohne <c>onDelete</c> an), das Loeschen scheitert also in der
        /// Datenbank. Ohne diese Abfrage bekaeme der Spielleiter einen rohen
        /// Fremdschluesselfehler zu sehen - dieselbe Stelle, die bei den Fragen schon
        /// <see cref="GameGridCoordinatesController.GameNamesUsingQuestionsAsync"/> abfaengt.
        /// </para>
        /// </summary>
        public async Task<Dictionary<Guid, List<string>>> GameNamesModeratedByAsync(IEnumerable<Guid> playerIds)
        {
            var ids = playerIds.Where(id => id != Guid.Empty).Distinct().ToList();

            if (ids.Count == 0)
                return [];

            var treffer = await EntitySet
                .Where(g => g.ModeratorPlayerId != null && ids.Contains(g.ModeratorPlayerId.Value))
                .Select(g => new { PlayerId = g.ModeratorPlayerId!.Value, g.Designation })
                .Distinct()
                .OrderBy(t => t.Designation)
                .ToListAsync();

            return treffer.GroupBy(t => t.PlayerId).ToDictionary(g => g.Key, g => g.Select(t => t.Designation).ToList());
        }

        /// <summary>Belegte und gespielte Zellen und die Mitspieler je Spiel, für die Spieleliste - zwei Abfragen für alle (M75, FP10).</summary>
        public async Task<Dictionary<Guid, SpielUebersicht>> UebersichtJeSpielAsync()
        {
            var zellen = await CurrentContext.GameGridCoordinates.AsNoTracking()
                .Where(c => c.QuestionBaseId != null)
                .GroupBy(c => c.GameId)
                .Select(g => new { Spiel = g.Key, Fragen = g.Count(), Gespielt = g.Count(c => c.IsDone) })
                .ToDictionaryAsync(z => z.Spiel);

            var plaetze = await CurrentContext.PlayerXGames.AsNoTracking()
                .Select(p => new { Spiel = p.GameId, p.Player.DisplayName, p.Player.Designation })
                .ToListAsync();

            var namen = plaetze
                .GroupBy(p => p.Spiel, p => string.IsNullOrWhiteSpace(p.DisplayName) ? p.Designation : p.DisplayName)
                .ToDictionary(g => g.Key, g => g.Order(StringComparer.CurrentCultureIgnoreCase).ToList());

            return zellen.Keys.Union(namen.Keys).ToDictionary(id => id, id => new SpielUebersicht(
                zellen.GetValueOrDefault(id)?.Fragen ?? 0,
                zellen.GetValueOrDefault(id)?.Gespielt ?? 0,
                namen.GetValueOrDefault(id) ?? []));
        }

        protected override IQueryable<Game> SetQueryAttributes(IQueryable<Game> query, Actions action)
        {
            if (action == Actions.Get)
            {
                // Kein eigenes AsNoTracking hier: die Basisklasse setzt es samt
                // Identitaetsaufloesung, und ein zweiter Aufruf wuerde sie wieder abschalten.
                query = query.Include(q => q.Headers)
                 .Include(q => q.GameGridCoordinates).ThenInclude(t => t.QuestionBase).ThenInclude(q => q!.Category)
                 .Include(q => q.GameGridCoordinates).ThenInclude(t => t.QuestionResults)
                 .Include(q => q.PlayerXGames).ThenInclude(t => t.Player)
                 .Include(q => q.Moderator)
                 .Include(q => q.GameTheme)
                 .Include(q => q.GameTeams)

                 // AP1: vier Sammlungen in EINER Abfrage vervielfachen sich (Kopfzeilen x Ergebnisse x Plaetze x Teams) -
                 // gemessen 26 s fuer ein gespieltes 10x10-Spiel, geteilt 33 ms. Gehalten von SpielLadenGeteiltUnitTests.
                 .AsSplitQuery();
            }

            return base.SetQueryAttributes(query, action);
        }

        protected override async Task<Game> BeforeActionAsync(Game entity, Actions action)
        {
            if ((action & Actions.DeleteActions) > 0)
            {
                // Das Aufraeumen steht sofort in der Datenbank; erst die Klammer bindet es an das
                // Speichern des Loeschens - ganz oder gar nicht (V05).
                await CurrentContext.EnsureTransactionUntilSaveAsync();

                using var ctrlPlayerXGame = new PlayerXGamesController(this);
                using var ctrlResults = new QuestionResultsController(this);
                using var ctrlCoordinate = new GameGridCoordinatesController(this);
                using var ctrlJoker = new PlayerJokersController(this);
                using var ctrlTeams = new GameTeamsController(this);

                // Joker vor den Zellen: sie haengen mit NO ACTION an Spiel und Zelle (M35 C7).
                await ctrlJoker.DeleteByGameIdAsync(entity.Id);
                await ctrlPlayerXGame.DeleteByGameIdAsync(entity.Id);
                await ctrlResults.DeleteByGameIdAsync(entity.Id);
                await ctrlCoordinate.DeleteByGameIdAsync(entity.Id);

                // Teams nach Zuteilungen und Ergebnissen: alle drei haengen mit NO ACTION (M37 T1).
                await ctrlTeams.DeleteByGameIdAsync(entity.Id);
            }

            return await base.BeforeActionAsync(entity, action);
        }

        /// <summary>
        /// „Spielaufbau zurücksetzen“: Joker, Ergebnisse, Zellen, Zuordnungen und Kopfzeilen gehen, in einer Klammer bis
        /// zum Speichern (V19, Muster V05). Joker vor den Zellen - sie hängen mit NO ACTION daran. Die Teams bleiben mit
        /// Name und Farbe stehen, nur ihr Sprecherstand geht auf den Anfang (M37 T2). Schreibt nicht selbst.
        /// </summary>
        public async Task ResetBuildAsync(Guid gameId)
        {
            await CurrentContext.EnsureTransactionUntilSaveAsync();

            using var ctrlJoker = new PlayerJokersController(this);
            using var ctrlResults = new QuestionResultsController(this);
            using var ctrlCells = new GameGridCoordinatesController(this);
            using var ctrlSeats = new PlayerXGamesController(this);
            using var ctrlHeaders = new HeadersController(this);
            using var ctrlTeams = new GameTeamsController(this);

            await ctrlJoker.DeleteByGameIdAsync(gameId);
            await ctrlResults.DeleteByGameIdAsync(gameId);
            await ctrlCells.DeleteByGameIdAsync(gameId);
            await ctrlSeats.DeleteByGameIdAsync(gameId);
            await ctrlHeaders.DeleteByGameIdAsync(gameId);
            await ctrlTeams.ResetSpeakersAsync(gameId);
        }

        protected override Task<Game> AfterActionAsync(Game entity, Actions action)
        {
            if (action == Actions.Get)
            {
                foreach (var result in entity.QuestionResults)
                {
                    // Rueckverweise nach dem Laden setzen.
                    result.Game = entity;

                    // ACHTUNG: DAS KANN NULL SEIN, und der Kommentar hier behauptete bis
                    // 2026-09-07 das Gegenteil ("must be existend!"). Wer aus dem Spiel
                    // genommen wurde, steht nicht mehr in der Mannschaft - seine
                    // Ergebniszeilen bleiben aber. In der Spieldatenbank lagen drei solche
                    // Zeilen, und "Naechster waehlt aus" fiel darueber mit einer
                    // NullReferenceException.
                    // WER DIESE EIGENSCHAFT LIEST, FILTERT AUF null. So machen es
                    // GameGridCoordinateViewModel.WinnerEntries und
                    // CurrentQuestionViewModel.CoordinateCorrectedAnsweredPlayers.
                    result.Player = entity.Players.FirstOrDefault(p => p.Id == result.PlayerId)!;

                    // Diese beiden sind gedeckt, und zwar durch den Weg hierher:
                    // Game.QuestionResults rechnet sich aus GameGridCoordinates.SelectMany,
                    // jedes Ergebnis haengt also an einer geladenen Zelle und wird hier immer
                    // gefunden. GEMESSEN 2026-09-07: ein Null-Schutz an dieser Stelle wurde
                    // absichtlich ausgebaut und die Zusicherung blieb gruen - er waere eine
                    // Vorsicht ohne belegten Anlass.
                    // Die Frage der Zelle DARF null sein (leere Zelle), das traegt QuestionBase
                    // als nullbarer Rueckverweis.
                    var zelle = entity.GameGridCoordinates
                        .First(c => c.Id == result.GameGridCoordinateId);

                    result.GameGridCoordinate = zelle;
                    result.QuestionBase = zelle.QuestionBase!;
                }
            }

            return base.AfterActionAsync(entity, action);
        }
    }
}