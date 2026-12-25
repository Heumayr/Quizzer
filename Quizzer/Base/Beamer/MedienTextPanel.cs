using System.Windows;
using System.Windows.Controls;

namespace Quizzer.Base.Beamer
{
    /// <summary>
    /// Ordnet ein Medium (erstes Kind) und seinen Text (zweites Kind): nebeneinander oder untereinander, je nachdem, wobei
    /// das Medium größer wird. Ein Panorama steht so über seinem Text, ein Hochformat daneben. Fehlt eines, bekommt das andere
    /// die ganze Fläche.
    /// </summary>
    public sealed class MedienTextPanel : Panel
    {
        /// <summary>Um so viel größer muss das Medium untereinander werden - sonst gewinnt nebeneinander, dort hat der Text mehr Platz.</summary>
        private const double Vorsprung = 1.2;

        private const double AnteilNebeneinander = 0.6;
        private const double AnteilUntereinander = 0.7;

        private bool untereinander;

        public static readonly DependencyProperty AbstandProperty = DependencyProperty.Register(
            nameof(Abstand), typeof(double), typeof(MedienTextPanel),
            new FrameworkPropertyMetadata(32d, FrameworkPropertyMetadataOptions.AffectsMeasure));

        public double Abstand { get => (double)GetValue(AbstandProperty); set => SetValue(AbstandProperty, value); }

        /// <summary>
        /// Weniger bleibt neben dem Medium nicht für den Text - sonst würde die Auflösung in einer schmalen Spalte winzig.
        /// Antwortkacheln setzen es klein, damit alle gleich angeordnet sind.
        /// </summary>
        public double MindestTextbreite { get; set; } = 360;

        private UIElement[] Sichtbar => InternalChildren.Cast<UIElement>().Where(k => k.Visibility != Visibility.Collapsed).ToArray();

        protected override Size MeasureOverride(Size availableSize)
        {
            foreach (UIElement kind in InternalChildren)
                if (kind.Visibility == Visibility.Collapsed)
                    kind.Measure(availableSize);

            var kinder = Sichtbar;

            if (kinder.Length < 2)
            {
                foreach (var kind in kinder)
                    kind.Measure(availableSize);

                return kinder.Length == 0 ? default : kinder[0].DesiredSize;
            }

            var (medium, text) = (kinder[0], kinder[1]);

            var neben = new Size(availableSize.Width * AnteilNebeneinander, availableSize.Height);
            var unter = new Size(availableSize.Width, availableSize.Height * AnteilUntereinander);

            medium.Measure(unter);
            var flaecheUnter = Flaeche(medium.DesiredSize);
            medium.Measure(neben);

            untereinander = flaecheUnter > Flaeche(medium.DesiredSize) * Vorsprung
                || availableSize.Width - medium.DesiredSize.Width - Abstand < MindestTextbreite;

            if (untereinander)
                medium.Measure(unter);

            var m = medium.DesiredSize;

            if (untereinander)
            {
                text.Measure(new Size(availableSize.Width, Math.Max(0, availableSize.Height - m.Height - Abstand)));
                return new Size(Math.Max(m.Width, text.DesiredSize.Width), m.Height + Abstand + text.DesiredSize.Height);
            }

            text.Measure(new Size(Math.Max(0, availableSize.Width - m.Width - Abstand), availableSize.Height));
            return new Size(m.Width + Abstand + text.DesiredSize.Width, Math.Max(m.Height, text.DesiredSize.Height));
        }

        private static double Flaeche(Size s) => s.Width * s.Height;

        protected override Size ArrangeOverride(Size finalSize)
        {
            var kinder = Sichtbar;

            if (kinder.Length < 2)
            {
                foreach (var kind in kinder)
                    kind.Arrange(new Rect(finalSize));

                return finalSize;
            }

            var (m, t) = (kinder[0].DesiredSize, kinder[1].DesiredSize);

            if (untereinander)
            {
                var oben = Math.Max(0, (finalSize.Height - m.Height - Abstand - t.Height) / 2);
                kinder[0].Arrange(new Rect((finalSize.Width - m.Width) / 2, oben, m.Width, m.Height));
                kinder[1].Arrange(new Rect((finalSize.Width - t.Width) / 2, oben + m.Height + Abstand, t.Width, t.Height));
                return finalSize;
            }

            var links = Math.Max(0, (finalSize.Width - m.Width - Abstand - t.Width) / 2);
            kinder[0].Arrange(new Rect(links, (finalSize.Height - m.Height) / 2, m.Width, m.Height));
            kinder[1].Arrange(new Rect(links + m.Width + Abstand, (finalSize.Height - t.Height) / 2, t.Width, t.Height));
            return finalSize;
        }
    }
}
