using Microsoft.EntityFrameworkCore;
using Quizzer.Logic.Controller.TypedControllers;

namespace Quizzer.Logic.Katalog
{
    /// <summary>
    /// Kategorien zählen, zusammenführen und aufräumen. <b>Gelöscht wird nur, was leer ist:</b> der Fremdschlüssel der Frage
    /// steht auf CASCADE, eine Kategorie mit Fragen nähme sie samt Schritten und Ergebnissen mit.
    /// </summary>
    public static class KategorienPflege
    {
        /// <param name="Verschoben">So viele Fragen liegen jetzt im Ziel.</param>
        /// <param name="Geblieben">So viele durfte das Konto nicht ändern - sie halten ihre Kategorie am Leben.</param>
        /// <param name="Geloescht">So viele Kategorien sind danach entfernt.</param>
        public sealed record Ergebnis(int Verschoben, int Geblieben, int Geloescht);

        /// <summary>Wie viele Fragen je Kategorie - alle, auch die nicht sichtbaren eines anderen Spielleiters.</summary>
        public static async Task<Dictionary<Guid, int>> CountQuestionsAsync()
        {
            using var fragen = new QuestionBasesController();

            return await fragen.EntitySet.AsNoTracking()
                .GroupBy(q => q.CategoryId)
                .Select(g => new { g.Key, Anzahl = g.Count() })
                .ToDictionaryAsync(g => g.Key, g => g.Anzahl);
        }

        /// <summary>
        /// Legt die Fragen der <paramref name="quellen"/> ins <paramref name="ziel"/> und entfernt die leeren Quellen, alles in
        /// einem Speichern.
        /// </summary>
        /// <param name="mitglied">
        /// Im Servermodus ohne Adminrecht: nur eigene und besitzerlose Fragen wandern, und die Quellen bleiben stehen - alles
        /// andere wiese der Server ab. Sonst <c>null</c>.
        /// </param>
        public static async Task<Ergebnis> MergeAsync(Guid ziel, IReadOnlyCollection<Guid> quellen, Guid? mitglied = null)
        {
            var weg = quellen.Where(id => id != ziel && id != Guid.Empty).Distinct().ToList();

            using var kategorien = new CategoriesController();
            using var fragen = new QuestionBasesController(kategorien);

            if (!await kategorien.EntitySet.AnyAsync(k => k.Id == ziel))
                throw new InvalidOperationException("Die Zielkategorie gibt es nicht mehr.");

            var betroffen = await fragen.EntitySet.Where(q => weg.Contains(q.CategoryId)).ToListAsync();
            var beweglich = betroffen.Where(q => mitglied == null || q.OwnerPlayerId == null || q.OwnerPlayerId == mitglied).ToList();

            foreach (var frage in beweglich)
                frage.CategoryId = ziel;

            var geloescht = 0;

            if (mitglied == null)
            {
                var leer = await kategorien.EntitySet.Where(k => weg.Contains(k.Id)).ToListAsync();
                kategorien.EntitySet.RemoveRange(leer);
                geloescht = leer.Count;
            }

            await kategorien.SaveChangesAsync();

            return new Ergebnis(beweglich.Count, betroffen.Count - beweglich.Count, geloescht);
        }

        /// <summary>Entfernt von den genannten Kategorien die, in denen keine Frage liegt; liefert ihre Zahl.</summary>
        public static async Task<int> DeleteEmptyAsync(IReadOnlyCollection<Guid> ids)
        {
            using var kategorien = new CategoriesController();
            var fragen = kategorien.CurrentContext.QuestionBases;

            var leer = await kategorien.EntitySet
                .Where(k => ids.Contains(k.Id) && !fragen.Any(q => q.CategoryId == k.Id))
                .ToListAsync();

            kategorien.EntitySet.RemoveRange(leer);
            await kategorien.SaveChangesAsync();

            return leer.Count;
        }
    }
}
