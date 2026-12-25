using Quizzer.Base;
using Quizzer.Views.Spielaufbau;

namespace Quizzer.Views
{
    /// <summary>Anschluss an <see cref="Spielaenderung"/> (M51, Nummer 1).</summary>
    public partial class EditGameViewModel : IHasUnsavedChanges
    {
        private Spielaenderung Aenderung => field ??= new Spielaenderung(() => Game);

        public bool HasUnsavedChanges => Aenderung.HasChanges;

        public string DiscardQuestion => Aenderung.DiscardQuestion;

        /// <summary>Ein Rasteraufbau, der noch auf seinen Anlauf wartet, darf nach dem Verwerfen keine Zellen mehr löschen.</summary>
        protected override Task OnClosed()
        {
            rebuildGridCts?.Cancel();
            return base.OnClosed();
        }
    }
}
