using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models;

namespace Quizzer.DataModels.Questions
{
    /// <summary>
    /// Was an mehreren Fragen auf einmal geändert wird. <c>null</c> heißt: dieses Feld bleibt je Frage, wie es ist.
    /// </summary>
    public sealed record Sammelaenderung(
        Guid? Kategorie = null, int? Punkte = null, int? Minuspunkte = null, Difficulty? Schwierigkeit = null, bool? Geteilt = null,
        bool? FaktenGeprueft = null)
    {
        public bool IstLeer => this == new Sammelaenderung();

        /// <summary>Reihenfolge und Minispiel kennen keine Minuspunkte - dieselbe Ausnahme wie bei einer neuen Frage.</summary>
        public static bool KenntMinuspunkte(QuestionBase frage) => QuestionTypeProfiles.For(frage.Typ).KnowsMinusPoints;

        /// <summary>Setzt die genannten Felder; <c>true</c>, wenn sich dadurch etwas geändert hat.</summary>
        public bool Wende(QuestionBase frage)
        {
            var vorher = Stand(frage);

            frage.CategoryId = Kategorie ?? frage.CategoryId;
            frage.Points = Punkte ?? frage.Points;
            frage.Difficulty = Schwierigkeit ?? frage.Difficulty;
            frage.IsShared = Geteilt ?? frage.IsShared;
            frage.KiUngeprueft = !FaktenGeprueft ?? frage.KiUngeprueft;

            if (KenntMinuspunkte(frage))
                frage.MinusPoints = Minuspunkte ?? frage.MinusPoints;

            return vorher != Stand(frage);
        }

        private static (Guid, int, int, Difficulty, bool, bool) Stand(QuestionBase frage)
            => (frage.CategoryId, frage.Points, frage.MinusPoints, frage.Difficulty, frage.IsShared, frage.KiUngeprueft);
    }
}
