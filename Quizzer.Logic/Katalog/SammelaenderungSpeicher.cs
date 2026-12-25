using Microsoft.EntityFrameworkCore;
using Quizzer.DataModels.Questions;
using Quizzer.Logic.Controller.TypedControllers;

namespace Quizzer.Logic.Katalog
{
    /// <summary>
    /// Schreibt eine <see cref="Sammelaenderung"/> auf mehrere Fragen, in einem Speichern. Gelesen wird frisch aus der
    /// Datenbank: die Fragenliste kann älter sein, und nur die geänderten Felder sollen geschrieben werden.
    /// </summary>
    public static class SammelaenderungSpeicher
    {
        /// <param name="Geaendert">So viele Fragen tragen jetzt einen anderen Wert.</param>
        /// <param name="Fremd">So viele gehören jemand anderem und blieben, wie sie sind.</param>
        public sealed record Ergebnis(int Geaendert, int Fremd);

        /// <param name="mitglied">Im Servermodus ohne Adminrecht: fremde Fragen bleiben unberührt, der Server wiese sie ab. Sonst <c>null</c>.</param>
        public static async Task<Ergebnis> ApplyAsync(IReadOnlyCollection<Guid> ids, Sammelaenderung aenderung, Guid? mitglied = null)
        {
            using var ctrl = new QuestionBasesController();

            var fragen = await ctrl.EntitySet.Where(q => ids.Contains(q.Id)).ToListAsync();
            var fremd = fragen.Where(q => mitglied != null && q.OwnerPlayerId != null && q.OwnerPlayerId != mitglied).ToList();
            var geaendert = fragen.Except(fremd).Count(aenderung.Wende);

            await ctrl.SaveChangesAsync();

            return new Ergebnis(geaendert, fremd.Count);
        }
    }
}
