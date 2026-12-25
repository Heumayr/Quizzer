using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;

namespace Quizzer.Base.Beamer
{
    /// <summary>
    /// Die Bühne der Frageanzeige: legt ihren Inhalt immer auf 900 Einheiten Höhe aus und skaliert das Ergebnis auf die
    /// wirkliche Fläche. Schriftgrößen und Abstände darin sind feste Zahlen, und Beamer, Vorschau und Spielleiterfenster
    /// zeigen trotzdem dieselben Verhältnisse.
    /// <para>
    /// Anders als eine <c>Viewbox</c> kennt der Inhalt die ganze Breite - Text bricht um, Bilder füllen die Fläche.
    /// </para>
    /// </summary>
    [ContentProperty(nameof(Child))]
    public sealed class Buehne : FrameworkElement
    {
        public const double Hoehe = 900;

        /// <summary>Auf hochkanten Flächen wird stattdessen die Höhe größer - schmaler als das wird es für Kacheln zu eng.</summary>
        public const double MindestBreite = 1200;

        private readonly ContainerVisual traeger = new();
        private UIElement? child;

        public Buehne() => AddVisualChild(traeger);

        /// <summary><c>false</c> reicht den Inhalt unverändert durch - etwa in einer Schrittansicht, die schon auf der Bühne des Beamers steht.</summary>
        public static readonly DependencyProperty AktivProperty = DependencyProperty.Register(
            nameof(Aktiv), typeof(bool), typeof(Buehne),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsMeasure));

        public bool Aktiv
        {
            get => (bool)GetValue(AktivProperty);
            set => SetValue(AktivProperty, value);
        }

        public UIElement? Child
        {
            get => child;
            set
            {
                if (child != null)
                {
                    traeger.Children.Remove(child);
                    RemoveLogicalChild(child);
                }

                child = value;

                if (child != null)
                {
                    AddLogicalChild(child);
                    traeger.Children.Add(child);
                }

                InvalidateMeasure();
            }
        }

        protected override int VisualChildrenCount => 1;

        protected override Visual GetVisualChild(int index) => traeger;

        protected override System.Collections.IEnumerator LogicalChildren
            => (child == null ? [] : new object[] { child }).GetEnumerator();

        /// <summary>Wie stark der Inhalt für diese Fläche skaliert wird.</summary>
        internal static double Faktor(Size flaeche)
            => flaeche.Width <= 0 || flaeche.Height <= 0
                ? 1
                : Math.Min(flaeche.Height / Hoehe, flaeche.Width / MindestBreite);

        protected override Size MeasureOverride(Size availableSize)
        {
            if (child == null)
                return default;

            if (!Aktiv)
            {
                child.Measure(availableSize);
                return child.DesiredSize;
            }

            var flaeche = new Size(
                double.IsInfinity(availableSize.Width) ? 1600 : availableSize.Width,
                double.IsInfinity(availableSize.Height) ? Hoehe : availableSize.Height);

            var faktor = Faktor(flaeche);
            child.Measure(new Size(flaeche.Width / faktor, flaeche.Height / faktor));

            return flaeche;
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            if (child == null)
                return finalSize;

            var faktor = Aktiv ? Faktor(finalSize) : 1;

            traeger.Transform = faktor == 1 ? null : new ScaleTransform(faktor, faktor);
            child.Arrange(new Rect(0, 0, finalSize.Width / faktor, finalSize.Height / faktor));

            return finalSize;
        }
    }
}
