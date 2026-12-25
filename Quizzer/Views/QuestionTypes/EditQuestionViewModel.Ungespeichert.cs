using Quizzer.Base;

namespace Quizzer.Views.QuestionTypes
{
    /// <summary>Anschluss an <see cref="Frageaenderung"/> (M51, Nummer 1).</summary>
    public partial class EditQuestionViewModel : IHasUnsavedChanges
    {
        private Frageaenderung Aenderung => field ??= new Frageaenderung(
            () => Question == null ? null : Zeileneditor?.Vorschau(Question) ?? Question,
            () => warteschlange.Count);

        public bool HasUnsavedChanges => Aenderung.HasChanges;

        public string DiscardQuestion => Aenderung.DiscardQuestion;
    }
}
