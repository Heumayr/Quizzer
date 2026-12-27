using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using System.Windows;

namespace Quizzer.Views.GameViews.QuestionViews.Typed
{
    /// <summary>Größe, Platz und Bewegung einer Kachel am Beamer.</summary>
    public sealed partial class StepDisplayItem
    {
        private const double Abgedunkelt = 0.45;

        /// <summary>
        /// Der Text, der hier einmal stehen wird - nur zum Ausrechnen der gemeinsamen Schriftgröße (<c>PassText.Messtext</c>).
        /// Gezeigt wird allein <see cref="DisplayText"/>, und der bleibt bis zum Aufdecken leer.
        /// </summary>
        public string Messtext => string.IsNullOrWhiteSpace(Step.StepText) ? Step.Designation ?? string.Empty : Step.StepText;

        public Visibility KacheltextVisibility => Sichtbar(HasText);

        /// <summary>Nur Text beginnt links neben der Taste, mit Medium steht beides mittig in der Kachel.</summary>
        public HorizontalAlignment InhaltAusrichtung => HasResource ? HorizontalAlignment.Center : HorizontalAlignment.Left;

        /// <summary>
        /// Klein neben dem Hinweis - außer beim neuesten, der steht groß in der Seitenspalte. Beim Lied (M54) nie: jede Stufe ist
        /// dieselbe Datei, und zwei Spieler liefen übereinander.
        /// </summary>
        public Visibility VorschaubildVisibility => Sichtbar(HasResource && !IstNeu && owner.QuestionType != QuestionType.Song);

        /// <summary>Was das kleine Bild lädt - <c>null</c>, solange es nicht zu sehen ist; auch eine unsichtbare Ansicht lädt ihr Medium.</summary>
        public QuestionStepResource? Vorschaubild => VorschaubildVisibility == Visibility.Visible ? Step : null;

        /// <summary>Text in der Seitenspalte nur bei der Auflösung; der Text eines Hinweises steht schon links.</summary>
        public Visibility SeitentextVisibility => Sichtbar(HasText && Step.IsFinish);

        /// <summary>Diese Antwort wurde gerade als richtig aufgedeckt - sie pulsiert einmal.</summary>
        public bool IstAufgeloest => IstAufloesungAmBeamer && ZeigtRichtig;

        /// <summary>
        /// Die falschen Antworten treten bei der Auflösung zurück - lesbar bleiben sie. Nur bei Multiple Choice mit markierter
        /// Lösung: bei Wahr/falsch und Reihenfolge ist keine Kachel „die falsche".
        /// </summary>
        public bool IstAbgedunkelt =>
            IstAufloesungAmBeamer
            && !Step.IsResult
            && owner.Question?.Typ == QuestionType.MultipleChoice
            && owner.LayoutReferenceSteps.Any(s => s.IsResult);

        /// <summary>Die Deckkraft, von der aus abgedunkelt wird; <c>NaN</c>, wenn sich nichts ändert.</summary>
        public double BlendeVon => IstAbgedunkelt ? 1.0 : double.NaN;

        /// <summary>Von welchem Platz im Raster die Kachel herüberwandert, in Feldern; null, wenn sie schon richtig steht.</summary>
        public Vector WandertVon { get; init; }

        private bool IstAufloesungAmBeamer => IsVisibleSlot && !owner.IsMasterView && owner.Step?.IsFinish == true;

        private static Visibility Sichtbar(bool wert) => wert ? Visibility.Visible : Visibility.Collapsed;
    }
}
