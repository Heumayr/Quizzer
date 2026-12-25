using Microsoft.EntityFrameworkCore;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using System;
using System.Collections.Generic;
using System.Text;

namespace Quizzer.Logic.Controller.TypedControllers
{
    public class GameGridCoordinatesController : GenericController<GameGridCoordinate>
    {
        public GameGridCoordinatesController()
        {
        }

        public GameGridCoordinatesController(ControllerBase other) : base(other)
        {
        }

        protected override IQueryable<GameGridCoordinate> SetQueryAttributes(IQueryable<GameGridCoordinate> query, Actions action)
        {
            if ((action & Actions.Get) > 0)
            {
                query = query.Include(c => c.QuestionResults);
            }

            return base.SetQueryAttributes(query, action);
        }

        protected override Task<GameGridCoordinate> BeforeActionAsync(GameGridCoordinate entity, Actions action)
        {
            if (Context != null && (action & Actions.WriteActions) > 0)
            {
                if (entity.Game != null)
                    entity.GameId = entity.Game.Id;

                if (entity.QuestionBase != null)
                    entity.QuestionBaseId = entity.QuestionBase.Id;

                if (entity.QuestionBaseId == Guid.Empty)
                    entity.QuestionBaseId = null;
            }

            return base.BeforeActionAsync(entity, action);
        }

        protected override Task<GameGridCoordinate> AfterActionAsync(GameGridCoordinate entity, Actions action)
        {
            return base.AfterActionAsync(entity, action);
        }

        /// <summary>
        /// Liefert je Frage die Bezeichnungen der Spiele, in deren Raster sie liegt - eine Abfrage für alle (AP18). Fragen ohne Spiel fehlen.
        /// <para>
        /// Gebraucht wird das vor dem Loeschen von Fragen:
        /// <c>GameGridCoordinate.QuestionBaseId</c> steht auf NO ACTION, das Loeschen scheitert
        /// also in der Datenbank. Ohne diese Abfrage bekaeme der Spielleiter einen rohen
        /// Fremdschluesselfehler zu sehen.
        /// </para>
        /// </summary>
        public async Task<Dictionary<Guid, List<string>>> GameNamesUsingQuestionsAsync(IEnumerable<Guid> questionIds)
        {
            var ids = questionIds.Where(id => id != Guid.Empty).Distinct().ToList();

            if (ids.Count == 0)
                return [];

            var treffer = await EntitySet
                .Where(c => c.QuestionBaseId != null && ids.Contains(c.QuestionBaseId.Value))
                .Select(c => new { QuestionId = c.QuestionBaseId!.Value, c.Game.Designation })
                .Distinct()
                .OrderBy(t => t.Designation)
                .ToListAsync();

            return treffer.GroupBy(t => t.QuestionId).ToDictionary(g => g.Key, g => g.Select(t => t.Designation).ToList());
        }

        /// <summary>
        /// In wie vielen der genannten Zellen schon gespielt wurde - Ergebnis oder eingelöster Joker, beide hängen mit
        /// NO ACTION an der Zelle (M35 C7) und verhindern ihr Löschen.
        /// </summary>
        public async Task<int> CountPlayedAsync(IEnumerable<Guid> cellIds)
        {
            var ids = cellIds?.Distinct().ToList() ?? [];

            if (ids.Count == 0)
                return 0;

            return await EntitySet.CountAsync(c => ids.Contains(c.Id)
                && (CurrentContext.QuestionResults.Any(r => r.GameGridCoordinateId == c.Id)
                    || CurrentContext.PlayerJokers.Any(j => j.GameGridCoordinateId == c.Id)));
        }

        /// <summary>Alle Fragen, die auf irgendeinem Spielfeld liegen - ohne das genannte Spiel.</summary>
        public async Task<HashSet<Guid>> QuestionIdsOnOtherFieldsAsync(Guid? exceptGameId)
            => await EntitySet
                .Where(c => c.QuestionBaseId != null && c.GameId != exceptGameId)
                .Select(c => c.QuestionBaseId!.Value)
                .Distinct()
                .ToHashSetAsync();

        public async Task<int> DeleteByGameIdAsync(Guid gameId)
        {
            return await EntitySet.Where(qr => qr.GameId == gameId)
                .ExecuteDeleteAsync();
        }

        /// <summary>Alle Zellen eines Spiels erledigt oder offen; offen nimmt den Zeitpunkt mit weg (M37 E06), erledigt laesst ihn.</summary>
        public async Task<int> UpdateIsDoneStateOfGame(Guid gameId, bool isDone)
        {
            return await EntitySet.Where(g => g.GameId == gameId)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(g => g.IsDone, isDone)
                    .SetProperty(g => g.PlayedAt, g => isDone ? g.PlayedAt : null));
        }

        public async Task<int> UpdatePhaseOfGame(Guid gameId, int phase)
        {
            return await EntitySet.Where(g => g.GameId == gameId)
                .ExecuteUpdateAsync(setters =>
                 setters.SetProperty(g => g.Phase, phase));
        }
    }
}