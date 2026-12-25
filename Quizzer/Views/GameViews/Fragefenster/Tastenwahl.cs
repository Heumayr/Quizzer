using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.Extentions;

namespace Quizzer.Views.GameViews.Fragefenster
{
    /// <summary>Was eine Frage mit Antworttasten auf die Telefone bringt - nur gerechnet, ohne Fenster und Server.</summary>
    /// <param name="Tasten">Taste und Text je Antwort.</param>
    /// <param name="Erlaubt">Wie viele Tasten ein Spieler wählen darf.</param>
    /// <param name="Reihenfolge">Ob die Folge der Tasten zählt (Reihenfolge und Zuordnung).</param>
    /// <param name="Begriffe">Zuordnung: zu welchem Begriff das Telefon gerade wählen lässt; sonst <c>null</c>.</param>
    /// <param name="WahrFalsch">Ob je Aussage wahr oder falsch gewählt wird.</param>
    internal sealed record Tastenwahl(Dictionary<string, string>? Tasten, int Erlaubt, bool Reihenfolge, List<string>? Begriffe, bool WahrFalsch)
    {
        internal static Tastenwahl Fuer(QuestionBase? frage)
        {
            var tasten = frage?.Steps.GetKeyDictionary();
            var reihenfolge = frage is OrderingQuestion or MatchingQuestion;
            var wahrFalsch = frage is TrueFalseQuestion;

            // Zuordnung: das Telefon zeigt, zu welchem Begriff gerade gewaehlt wird.
            var begriffe = frage is MatchingQuestion
                ? frage.Steps
                    .Where(s => !s.IsStart && !s.IsFinish && s.SolutionNumber > 0)
                    .OrderBy(s => s.SolutionNumber)
                    .Select(s => s.PartnerText)
                    .ToList()
                : null;

            // Bei der Reihenfolge muessen alle Tasten gewaehlt werden - die Zahl kommt aus den Tasten selbst, nicht aus dem
            // gespeicherten Wert, der hinter einer umgewandelten Frage zuruecksein kann. Minispiel Mehrheit: genau eine Option
            // (M35 B2) - fest, damit eine umgewandelte Frage keine Mehrfachstimme behaelt.
            var erlaubt = frage is MinigameQuestion ? 1
                : reihenfolge || wahrFalsch ? Math.Max(tasten?.Count ?? 1, 1)
                : frage?.BuzzerMaxAllowedKeySelect ?? 1;

            return new(tasten, erlaubt, reihenfolge, begriffe, wahrFalsch);
        }
    }
}
