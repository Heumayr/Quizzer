using System.Windows;
using System.Windows.Controls;

namespace Quizzer.Base.Zoom
{
    /// <summary>
    /// Trägt den vergrößerten Inhalt eines Fensters (Vorlage „Zoomfenster" in <c>Styles/Zoom.xaml</c>). Solange der Platz reicht, legt
    /// sie wie ohne Zoom aus - Text bricht um. Erst unter <see cref="Mindestgroesse"/> hält sie die Größe und bietet Rollbalken an.
    /// </summary>
    public sealed class Zoomflaeche : ScrollViewer
    {
        /// <summary>So breit ist jeder Rollbalken im Programm (<c>Styles/Rollbalken.xaml</c>) - nicht so breit, wie Windows sie macht.</summary>
        public const double Balkenstaerke = 12;

        public Zoomflaeche()
        {
            Focusable = false;
            IsTabStop = false;
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
        }

        public double Faktor { get; set; } = 1;

        /// <summary>So viel Platz braucht der Inhalt in Originalgröße. 0 heißt: keine Grenze.</summary>
        public Size Mindestgroesse { get; set; }

        protected override Size MeasureOverride(Size constraint)
        {
            var (breite, hoehe) = Auslegung(constraint, Mindestgroesse, Faktor, Balkenstaerke, Balkenstaerke);

            HorizontalScrollBarVisibility = breite is null ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Visible;
            VerticalScrollBarVisibility = hoehe is null ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Visible;

            if (Content is FrameworkElement inhalt)
            {
                inhalt.Width = breite ?? double.NaN;
                inhalt.Height = hoehe ?? double.NaN;
            }

            return base.MeasureOverride(constraint);
        }

        /// <summary>
        /// Die festzuhaltende Größe je Richtung, <c>null</c> = der Inhalt passt und füllt die Fläche. Ohne Zoom immer <c>null</c>:
        /// dann verhält sich das Fenster wie vor M67.
        /// </summary>
        internal static (double? Breite, double? Hoehe) Auslegung(Size platz, Size mindest, double faktor, double balkenBreite, double balkenHoehe)
        {
            if (faktor <= 1)
                return (null, null);

            bool ZuSchmal(double abzug) => mindest.Width * faktor > platz.Width - abzug;
            bool ZuNiedrig(double abzug) => mindest.Height * faktor > platz.Height - abzug;

            // Ein Balken nimmt der anderen Richtung Platz weg und kann dort den zweiten noetig machen.
            var quer = ZuSchmal(0);
            var hoch = ZuNiedrig(quer ? balkenHoehe : 0);
            quer = quer || (hoch && ZuSchmal(balkenBreite));
            hoch = hoch || (quer && ZuNiedrig(balkenHoehe));

            return (quer ? mindest.Width : null, hoch ? mindest.Height : null);
        }
    }
}
