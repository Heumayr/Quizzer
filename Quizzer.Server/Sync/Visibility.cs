using Microsoft.EntityFrameworkCore;
using Quizzer.Logic.Context;
using Quizzer.Server.Auth;

namespace Quizzer.Server.Sync
{
    /// <summary>
    /// Was ein Konto sehen darf (M9, Rueckfrage „eigene + geteilte"). Die Regeln stehen
    /// <b>in den Abfragen</b>, nicht nachgelagert im Speicher (standards-sicherheit A01).
    /// <list type="bullet">
    /// <item>Spiele: als Gamemaster angelegt, oder als Mitspieler eingetragen.</item>
    /// <item>Zellen, Ergebnisse und eingeloeste Joker: im geleiteten Spiel immer, als Mitspieler erst, wenn es gespielt
    /// ist (M68) - sonst laese er die Fragen vorab.</item>
    /// <item>Fragen: eigene, besitzerlose, geteilte - und alle, die in einem solchen Spiel
    /// stecken oder dort ein Ergebnis haben.</item>
    /// <item>Kategorien, Designs, Mitspieler: alle (ohne Kennwort-Hash).</item>
    /// </list>
    /// Der Admin sieht alles.
    /// </summary>
    internal static class Visibility
    {
        public static IQueryable<Guid> GameIds(DataContext context, CurrentAccount account)
        {
            if (account.IsAdmin)
                return context.Games.Select(g => g.Id);

            var me = account.PlayerId;
            return context.Games
                .Where(g => g.ModeratorPlayerId == me || context.PlayerXGames.Any(x => x.GameId == g.Id && x.PlayerId == me))
                .Select(g => g.Id);
        }

        /// <summary>
        /// Die Spiele, deren Spielfeld das Konto sehen darf (M68). Gespielt heisst: jede Zelle mit Frage ist erledigt.
        /// <c>Game.State</c> taugt dafuer nicht, <c>Finished</c> setzt niemand. Ein Spiel ohne Gamemaster darf jeder
        /// uebernehmen (<c>WriteRules</c>), es bleibt deshalb offen.
        /// </summary>
        public static IQueryable<Guid> BoardGameIds(DataContext context, CurrentAccount account)
        {
            var games = GameIds(context, account);

            if (account.IsAdmin)
                return games;

            var me = account.PlayerId;
            return context.Games
                .Where(g => games.Contains(g.Id)
                    && (g.ModeratorPlayerId == null
                        || g.ModeratorPlayerId == me
                        || (context.GameGridCoordinates.Any(c => c.GameId == g.Id && c.QuestionBaseId != null)
                            && !context.GameGridCoordinates.Any(c => c.GameId == g.Id && c.QuestionBaseId != null && !c.IsDone))))
                .Select(g => g.Id);
        }

        public static IQueryable<Guid> QuestionIds(DataContext context, CurrentAccount account)
        {
            if (account.IsAdmin)
                return context.QuestionBases.Select(q => q.Id);

            var me = account.PlayerId;
            var games = BoardGameIds(context, account);

            return context.QuestionBases
                .Where(q => q.OwnerPlayerId == null
                    || q.OwnerPlayerId == me
                    || q.IsShared
                    || context.GameGridCoordinates.Any(c => c.QuestionBaseId == q.Id && games.Contains(c.GameId))
                    || context.QuestionResults.Any(r => r.QuestionBaseId == q.Id && games.Contains(r.GameId)))
                .Select(q => q.Id);
        }
    }
}
