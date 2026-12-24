using Quizzer.Base;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace Quizzer.Views.GameViews.QuestionViews.Typed
{
    /// <summary>
    /// Pegelbalken, die sich bewegen, solange etwas spielt. Sie messen nichts - sie zeigen nur, <i>dass</i> es läuft.
    /// <para>
    /// Die einzige Dauerbewegung der Frageanzeige: sie bedeutet „spielt gerade" und endet mit der Wiedergabe.
    /// </para>
    /// </summary>
    public sealed class Pegelanzeige : UniformGrid
    {
        private static readonly double[] Ruhe = [0.25, 0.5, 0.35, 0.7, 0.45, 0.6, 0.3, 0.5, 0.25];

        private readonly List<ScaleTransform> balken = [];
        private bool laeuft;

        public Pegelanzeige()
        {
            Rows = 1;

            foreach (var hoehe in Ruhe)
            {
                var skala = new ScaleTransform(1, hoehe);
                balken.Add(skala);
                Children.Add(new Rectangle
                {
                    Fill = Brushes.Wheat,
                    Margin = new Thickness(6, 0, 6, 0),
                    RenderTransformOrigin = new Point(0.5, 0.5),
                    RenderTransform = skala,
                });
            }

            Deckkraft();
        }

        /// <summary>Ob gerade etwas spielt.</summary>
        public bool Laeuft
        {
            get => laeuft;
            set
            {
                if (laeuft == value)
                    return;

                laeuft = value;
                Deckkraft();

                for (var i = 0; i < balken.Count; i++)
                    balken[i].BeginAnimation(ScaleTransform.ScaleYProperty, value && Bewegung.Aktiv ? Ausschlag(i) : null);
            }
        }

        /// <summary>Steht die Wiedergabe, sind die Balken blass - so sieht man auch ohne Bewegung, ob etwas läuft.</summary>
        private void Deckkraft() => Opacity = laeuft ? 1 : 0.4;

        private static DoubleAnimation Ausschlag(int i) => new(0.2, 0.7 + i * 3 % 4 * 0.1, TimeSpan.FromMilliseconds(380 + i * 5 % 7 * 60))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
        };
    }
}
