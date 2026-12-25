using Quizzer.DataModels.Models;
using Quizzer.DataModels.Questions;
using Quizzer.Logic.Controller.TypedControllers;

namespace Quizzer.Views.QuestionTypes.Editorteile
{
    /// <summary>
    /// Dubletten (M32, 2026-10-23): ähnelt der Fragetext einer vorhandenen Frage, steht eine
    /// <b>Warnung</b> in der Liste unter dem Editor - schon beim Tippen, nicht erst beim Speichern.
    /// <para>
    /// <b>Warum keine Rückfrage beim Speichern:</b> sie hielte „Speichern und nächste" bei jeder
    /// Ähnlichkeit an, und in den Tests stünde ein echtes Fenster offen. Gesperrt wird nichts -
    /// zwei Fragen zum selben Ding können gewollt sein (leicht und schwer).
    /// </para>
    /// </summary>
    public sealed class Dublettenpruefung
    {
        public const string DuplicateCode = "possible-duplicate";

        private List<FragenAehnlichkeit.Kandidat> vergleich = new();

        internal async Task LadeVergleichAsync()
        {
            using var ctrl = new QuestionBasesController();
            var alle = await ctrl.GetAllAsync();

            vergleich = DataModels.QuestionOwnership.VisibleTo(alle)
                .Select(q => new FragenAehnlichkeit.Kandidat(q.Id, q.QuestionText, q.Designation))
                .ToList();
        }

        /// <summary>Nach dem Speichern: die Frage ist ab jetzt selbst Vergleich für die nächste.</summary>
        internal void Merke(QuestionBase frage)
        {
            if (frage.Id == Guid.Empty)
                return;

            vergleich.RemoveAll(k => k.Id == frage.Id);
            vergleich.Add(new(frage.Id, frage.QuestionText, frage.Designation));
        }

        internal IEnumerable<ValidationIssue> Pruefe(QuestionBase frage)
        {
            foreach (var (gleiche, wert) in FragenAehnlichkeit.Finde(frage.QuestionText, vergleich, frage.Id))
            {
                yield return new ValidationIssue(DuplicateCode, ValidationSeverity.Warning,
                    $"Ähnliche Frage schon vorhanden ({wert:P0}): „{gleiche.Bezeichnung}“ - {Bezeichnung.AusFragetext(gleiche.Fragetext, 90)}",
                    nameof(QuestionBase.QuestionText));
            }
        }
    }
}
