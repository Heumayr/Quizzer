using Quizzer.DataModels.Models;
using Quizzer.DataModels.Models.Base;
using Quizzer.DataModels.Questions;

namespace Quizzer.Views.GameViews.Fragefenster
{
    /// <summary>
    /// Welche Antworten der Beamer schon gezeigt hat (M62): Telefone und Zuschauer bekommen sie erst mit ihm. Bis dahin lagen
    /// alle schon beim Öffnen der Frage auf den Telefonen, noch bevor sie vorgelesen war. Zurückblättern nimmt keine zurück.
    /// </summary>
    internal sealed class Antwortaufdeckung(Func<QuestionBase?> frage)
    {
        private readonly HashSet<string> gezeigt = new(StringComparer.Ordinal);

        private bool BlaettertAuf => frage() is { } f && QuestionTypeProfiles.For(f.Typ).RevealsKeysStepwise;

        /// <summary>Die aufgedeckten Tasten; <c>null</c>, wenn die Art nicht aufblättert und alle sofort gelten.</summary>
        internal IReadOnlyCollection<string>? Tasten => BlaettertAuf ? gezeigt.ToList() : null;

        /// <summary>Ob alle Antworten stehen - vorher läuft keine Zeit.</summary>
        internal bool Vollstaendig => !BlaettertAuf || Antworten().All(s => gezeigt.Contains(s.QuestionViewKey));

        /// <summary>Am Beamer steht dieser Schritt: alles bis zu ihm ist aufgedeckt.</summary>
        /// <returns>Ob eine Antwort dazugekommen ist.</returns>
        internal bool Zeige(QuestionStepResource? schritt)
        {
            if (schritt == null || !BlaettertAuf)
                return false;

            var vorher = gezeigt.Count;
            gezeigt.UnionWith(Antworten().Where(s => s.SequenceNumber <= schritt.SequenceNumber).Select(s => s.QuestionViewKey));

            return gezeigt.Count > vorher;
        }

        private IEnumerable<QuestionStepResource> Antworten()
            => (frage()?.OrderedSteps ?? []).Where(s => !s.IsStart && !s.IsFinish && !s.IsQuestionOnly);
    }
}
