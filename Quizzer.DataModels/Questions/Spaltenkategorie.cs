using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;

namespace Quizzer.DataModels.Questions
{
    /// <summary>
    /// Welche Kategorie eine Spalte des Spielfelds hat: die, die wie ihre Überschrift heißt - sonst die, die in der Spalte
    /// schon am häufigsten liegt. Dieselbe Regel wie beim Füllen leerer Zellen (<see cref="SpielfeldFueller"/>).
    /// </summary>
    public static class Spaltenkategorie
    {
        /// <param name="fragen">Löst Zellen auf, die nur die Kennung ihrer Frage tragen.</param>
        public static Guid? Fuer(Game spiel, int x, IEnumerable<QuestionBase> fragen, IEnumerable<Category> kategorien)
        {
            var kopf = spiel.Headers.FirstOrDefault(h => h.HeaderType == HeaderType.Column && h.Index == x)?.Designation?.Trim();

            if (!string.IsNullOrEmpty(kopf)
                && kategorien.FirstOrDefault(k => string.Equals(k.Designation?.Trim(), kopf, StringComparison.CurrentCultureIgnoreCase)) is { } gleichnamig)
                return gleichnamig.Id;

            var nachId = fragen.ToDictionary(q => q.Id, q => q.CategoryId);

            return spiel.GameGridCoordinates
                .Where(c => c.X == x)
                .Select(c => c.QuestionBase?.CategoryId
                    ?? (c.QuestionBaseId is { } id && nachId.TryGetValue(id, out var kategorie) ? kategorie : Guid.Empty))
                .Where(id => id != Guid.Empty)
                .GroupBy(id => id)
                .OrderByDescending(g => g.Count())
                .Select(g => (Guid?)g.Key)
                .FirstOrDefault();
        }
    }
}
