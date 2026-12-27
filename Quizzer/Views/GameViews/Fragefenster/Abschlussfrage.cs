using Quizzer.Base;

namespace Quizzer.Views.GameViews.Fragefenster
{
    /// <summary>
    /// Fragt beim Schließen nach, wenn gewertet, aber die Zelle nicht abgeschlossen ist (M82). Die Punkte sind dann gebucht, und
    /// das Feld stand trotzdem wieder offen im Raster - gemerkt hat man es erst beim nächsten Klick darauf.
    /// </summary>
    internal sealed class Abschlussfrage(IAbschlussFenster fenster)
    {
        private bool gewuenscht;

        /// <summary>Vor dem Schließen, solange das Fenster noch steht.</summary>
        internal void Stelle()
            => gewuenscht = fenster is { IstGewertet: true, IsDone: false, SchliesstGeradeAb: false } && UserPrompt.Confirm(
                "Die Frage ist gewertet, die Zelle aber noch offen. Jetzt abschließen?"
                + Environment.NewLine + Environment.NewLine
                + "Bei „Nein“ bleiben die Punkte gebucht und die Frage lässt sich noch einmal öffnen.",
                "Zelle abschließen");

        /// <summary>Nach dem Buchen. Scheiterte es, bleibt die Zelle offen - wie bei „Speichern und Zelle abschließen“.</summary>
        internal async Task ErledigeAsync()
        {
            if (!gewuenscht || fenster.IsDone || fenster.BewertungOffen)
                return;

            fenster.IsDone = true;
            await fenster.VMSaveAsync();
        }
    }
}
