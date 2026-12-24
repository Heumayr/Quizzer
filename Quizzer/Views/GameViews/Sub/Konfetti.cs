using Quizzer.Base;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;

namespace Quizzer.Views.GameViews.Sub
{
    /// <summary>
    /// Konfetti über der Siegerehrung am Beamer (Nutzerwunsch 2026-12-24). Regnet einmal, wenn es sichtbar wird, und hört
    /// von selbst auf; folgt dem Schalter von <see cref="Bewegung"/>.
    /// <para>
    /// <b>Gezeichnet statt aus Elementen gebaut:</b> die Stücke stehen als Zahlen da, jedes Bild zeichnet sie neu - so kommt
    /// nichts in den Auslegebaum, und danach hängt auch nichts mehr am Bildtakt.
    /// </para>
    /// </summary>
    public sealed class Konfetti : FrameworkElement
    {
        private const int Anzahl = 160;

        /// <summary>Der Sieger springt nach 0,7 s herein (<c>UcStatsView</c>) - dann fallen die ersten Stücke.</summary>
        private const double Vorlauf = 0.7;

        private const double Dauer = 6;

        private static readonly Brush[] Farben =
        [
            Farbe(0xFF, 0xD5, 0x4A), Farbe(0x4F, 0xC3, 0xF7), Farbe(0xFF, 0x6B, 0x9D), Farbe(0x7E, 0xE2, 0xA8), Farbe(0xB3, 0x88, 0xFF),
        ];

        private readonly Stopwatch uhr = new();
        private Stueck[] stuecke = [];
        private bool laeuft;

        public Konfetti()
        {
            IsHitTestVisible = false;
            ClipToBounds = true;
            Loaded += (_, _) => Starte();
            Unloaded += (_, _) => Halte();
            IsVisibleChanged += (_, e) =>
            {
                if (e.NewValue is true)
                    Starte();
                else
                    Halte();
            };
        }

        private void Starte()
        {
            if (laeuft || !IsLoaded || !IsVisible || !Bewegung.Aktiv)
                return;

            stuecke = Enumerable.Range(0, Anzahl).Select(i => new Stueck(
                X: Random.Shared.NextDouble(),
                Start: Vorlauf + Random.Shared.NextDouble() * 2.2,
                Fallzeit: 2.2 + Random.Shared.NextDouble() * 1.6,
                Pendel: Random.Shared.NextDouble() * Math.Tau,
                Drehung: 180 + Random.Shared.NextDouble() * 540,
                Breite: 10 + Random.Shared.NextDouble() * 8,
                Farbe: Farben[i % Farben.Length])).ToArray();

            laeuft = true;
            uhr.Restart();
            CompositionTarget.Rendering += NaechstesBild;
        }

        private void Halte()
        {
            if (!laeuft)
                return;

            // Rendering ist statisch: bliebe die Anmeldung stehen, hielte sie das geschlossene Fenster am Leben.
            laeuft = false;
            CompositionTarget.Rendering -= NaechstesBild;
            uhr.Stop();
            InvalidateVisual();
        }

        private void NaechstesBild(object? sender, EventArgs e)
        {
            if (uhr.Elapsed.TotalSeconds > Vorlauf + Dauer)
                Halte();
            else
                InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (!laeuft)
                return;

            var zeit = uhr.Elapsed.TotalSeconds;

            foreach (var s in stuecke)
            {
                var anteil = (zeit - s.Start) / s.Fallzeit;

                if (anteil is < 0 or > 1)
                    continue;

                var x = s.X * ActualWidth + Math.Sin(s.Pendel + anteil * 9) * 34;
                var y = -30 + anteil * (ActualHeight + 60);

                dc.PushTransform(new TranslateTransform(x, y));
                dc.PushTransform(new RotateTransform(s.Drehung * anteil));

                // Die Hoehe schwankt: das Stueck flattert.
                var hoehe = s.Breite * 1.6 * (0.25 + 0.75 * Math.Abs(Math.Cos(s.Pendel + anteil * 14)));
                dc.DrawRectangle(s.Farbe, null, new Rect(-s.Breite / 2, -hoehe / 2, s.Breite, hoehe));

                dc.Pop();
                dc.Pop();
            }
        }

        private static Brush Farbe(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        private sealed record Stueck(double X, double Start, double Fallzeit, double Pendel, double Drehung, double Breite, Brush Farbe);
    }
}
