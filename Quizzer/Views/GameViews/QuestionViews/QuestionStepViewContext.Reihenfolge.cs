using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using System.Windows;

namespace Quizzer.Views.GameViews.QuestionViews
{
    /// <summary>
    /// Reihenfolge (M12): gespielt wird gemischt, bei der Auflösung stehen die Elemente in der richtigen Folge
    /// (Nutzerwunsch 2026-12-27). Die Tasten gehen mit - die Abgabe auf der Spielerkarte nennt sie.
    /// </summary>
    public partial class QuestionStepViewContext
    {
        private bool OrdnetSich => Question?.Typ == QuestionType.Ordering && Step?.IsFinish == true;

        /// <summary>Die Schritte in der Folge ihrer Kacheln. Ein Element ohne Platz steht hinten, statt zu verschwinden.</summary>
        private QuestionStepResource[] Kachelfolge(QuestionStepResource[] gemischt)
            => OrdnetSich
                ? [.. gemischt.OrderBy(s => s.SolutionNumber > 0 ? s.SolutionNumber : int.MaxValue)]
                : gemischt;

        /// <summary>
        /// Wo die Kachel bis eben stand, von ihrem neuen Platz aus in Feldern gezählt - von dort wandert sie herüber. Nur am
        /// Beamer: die Spielleitung liest den Platz schon die ganze Zeit an der Kachel.
        /// </summary>
        private Vector WegInFeldern(int von, int nach)
        {
            var spalten = DisplayGridColumns;

            return IsMasterView || von == nach
                ? default
                : new Vector(von % spalten - nach % spalten, von / spalten - nach / spalten);
        }
    }
}
