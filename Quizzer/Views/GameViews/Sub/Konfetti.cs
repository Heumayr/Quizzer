using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;

namespace Quizzer.Views.GameViews.Sub
{
    /// <summary>
    /// Die Teilchen am Beamer (Nutzerwunsch 2026-12-24): über der Siegerehrung einmal Konfetti, Glut, Splitter oder Goldstaub -
    /// je nach Animationsstil des Designs. Mit <see cref="Dauerhaft"/> die stille Fassung hinter dem Spielfeld, die nur
    /// Dark Fantasy und Elegant haben. Folgt dem Schalter von <see cref="Bewegung"/>.
    /// <para>
    /// <b>Gezeichnet statt aus Elementen gebaut:</b> die Stücke stehen als Zahlen da, jedes Bild zeichnet sie neu - so kommt
    /// nichts in den Auslegebaum, und nach dem Ende hängt auch nichts mehr am Bildtakt.
    /// </para>
    /// </summary>
    public sealed class Konfetti : FrameworkElement
    {
        private const double Dauer = 6;
        private const int AnzahlDauerhaft = 28;

        private static readonly Color[] Bunt = [Rgb(0xFFD54A), Rgb(0x4FC3F7), Rgb(0xFF6B9D), Rgb(0x7EE2A8), Rgb(0xB388FF)];
        private static readonly Color[] Glut = [Rgb(0xFF7A1A), Rgb(0xFFB347), Rgb(0xFF4D1A), Rgb(0xFFD9A0)];
        private static readonly Color[] Leuchtfarben = [Rgb(0x00F0FF), Rgb(0xFF2BD6), Rgb(0xB6FF00)];
        private static readonly Color[] Gold = [Rgb(0xE8C87A), Rgb(0xF6E7BD), Rgb(0xC9A24B)];

        private readonly Stopwatch uhr = new();
        private Stueck[] stuecke = [];
        private AnimationScheme schema;
        private bool laeuft;

        /// <summary>Der Sieger kommt nach 0,7 s herein (<c>UcStatsView</c>) - dann fallen die ersten Stücke.</summary>
        public double Vorlauf { get; set; } = 0.7;

        public int Anzahl { get; set; } = 160;

        /// <summary>Wenige, blasse Teilchen ohne Ende - Stimmung hinter dem Spielfeld, kein Jubel.</summary>
        public bool Dauerhaft { get; set; }

        /// <summary>Beginnt nicht von selbst, nur mit <see cref="Spiele"/> - für die Vorschau.</summary>
        public bool VonHand { get; set; }

        public Konfetti()
        {
            IsHitTestVisible = false;
            ClipToBounds = true;
            Loaded += (_, _) => VonSelbst();
            Unloaded += (_, _) => Halte();
            IsVisibleChanged += (_, e) =>
            {
                if (e.NewValue is true)
                    VonSelbst();
                else
                    Halte();
            };
        }

        private void VonSelbst()
        {
            if (!laeuft && !VonHand)
                Spiele(Bewegung.Schema);
        }

        /// <summary>Beginnt von vorn, in diesem Stil.</summary>
        public void Spiele(AnimationScheme stil)
        {
            Halte();

            if (!IsLoaded || !IsVisible || !Bewegung.Aktiv)
                return;

            if (Dauerhaft && stil is not (AnimationScheme.DarkFantasy or AnimationScheme.Elegant))
                return;

            schema = stil;
            stuecke = Enumerable.Range(0, Dauerhaft ? AnzahlDauerhaft : Anzahl).Select(Neu).ToArray();
            laeuft = true;
            uhr.Restart();
            CompositionTarget.Rendering += NaechstesBild;
        }

        private Stueck Neu(int i)
        {
            var (farben, start, zeit, groesse) = schema switch
            {
                AnimationScheme.DarkFantasy => (Glut, 2.0, 2.4 + Zufall(1.8), 9 + Zufall(15)),
                AnimationScheme.Neon => (Leuchtfarben, 1.8, 0.7 + Zufall(0.6), 16 + Zufall(26)),
                AnimationScheme.Elegant => (Gold, 1.6, 3 + Zufall(1.4), 5 + Zufall(6)),
                _ => (Bunt, 2.2, 2.2 + Zufall(1.6), 10 + Zufall(8)),
            };

            if (Dauerhaft)
                zeit *= 4;

            var farbe = farben[i % farben.Length];

            return new Stueck(
                X: Zufall(1),
                Start: Dauerhaft ? -Zufall(zeit) : Vorlauf + Zufall(start),
                Laufzeit: zeit,
                Pendel: Zufall(Math.Tau),
                Drehung: 180 + Zufall(540),
                // In Punkten bei 720 Zeilen: am Full-HD-Beamer groesser, in der Vorschau kleiner.
                Groesse: groesse * Math.Clamp(ActualHeight / 720, 0.5, 3),
                Farbe: schema is AnimationScheme.DarkFantasy or AnimationScheme.Elegant ? Leuchtpunkt(farbe) : Voll(farbe));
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
            if (!Dauerhaft && uhr.Elapsed.TotalSeconds > Vorlauf + Dauer)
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
                var anteil = (zeit - s.Start) / s.Laufzeit;

                if (Dauerhaft)
                    anteil -= Math.Floor(anteil);

                if (anteil is < 0 or > 1)
                    continue;

                switch (schema)
                {
                    case AnimationScheme.DarkFantasy:
                        Punkt(dc, s, anteil, y: ActualHeight * (1.02 - anteil * 0.95), schrumpft: 0.6);
                        break;

                    case AnimationScheme.Elegant:
                        Punkt(dc, s, anteil, y: ActualHeight * (anteil * 0.95 - 0.02), schrumpft: 0);
                        break;

                    case AnimationScheme.Neon:
                        Splitter(dc, s, anteil);
                        break;

                    default:
                        Papier(dc, s, anteil);
                        break;
                }
            }
        }

        /// <summary>Glut und Goldstaub: ein weicher Punkt, der pendelt, aufglimmt und wieder vergeht.</summary>
        private void Punkt(DrawingContext dc, Stueck s, double anteil, double y, double schrumpft)
        {
            var x = s.X * ActualWidth + Math.Sin(s.Pendel + anteil * 7) * 26;
            var radius = s.Groesse * (1 - schrumpft * anteil);

            dc.PushOpacity(Math.Sin(anteil * Math.PI) * (Dauerhaft ? 0.7 : 1));
            dc.DrawEllipse(s.Farbe, null, new Point(x, y), radius, radius);
            dc.Pop();
        }

        /// <summary>Neon: ein Strich fliegt aus der Mitte geradeaus nach außen, erst schnell, dann langsamer.</summary>
        private void Splitter(DrawingContext dc, Stueck s, double anteil)
        {
            var weg = 1 - Math.Pow(1 - anteil, 3);
            var weit = weg * Math.Max(ActualWidth, ActualHeight) * (0.3 + 0.4 * s.X);

            dc.PushTransform(new TranslateTransform(ActualWidth / 2, ActualHeight / 2));
            dc.PushTransform(new RotateTransform(s.Pendel * 180 / Math.PI));
            dc.PushOpacity(1 - anteil);
            dc.DrawRectangle(s.Farbe, null, new Rect(weit, -1.5, s.Groesse, 3));
            dc.Pop();
            dc.Pop();
            dc.Pop();
        }

        private void Papier(DrawingContext dc, Stueck s, double anteil)
        {
            var x = s.X * ActualWidth + Math.Sin(s.Pendel + anteil * 9) * 34;
            var y = -30 + anteil * (ActualHeight + 60);

            dc.PushTransform(new TranslateTransform(x, y));
            dc.PushTransform(new RotateTransform(s.Drehung * anteil));

            // Die Hoehe schwankt: das Stueck flattert.
            var hoehe = s.Groesse * 1.6 * (0.25 + 0.75 * Math.Abs(Math.Cos(s.Pendel + anteil * 14)));
            dc.DrawRectangle(s.Farbe, null, new Rect(-s.Groesse / 2, -hoehe / 2, s.Groesse, hoehe));

            dc.Pop();
            dc.Pop();
        }

        private static double Zufall(double bis) => Random.Shared.NextDouble() * bis;

        private static Color Rgb(int rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

        private static Brush Voll(Color farbe) => Bewegung.Gefroren(new SolidColorBrush(farbe));

        private static Brush Leuchtpunkt(Color farbe)
        {
            var schein = Color.FromArgb(0x70, farbe.R, farbe.G, farbe.B);
            var aus = Color.FromArgb(0, farbe.R, farbe.G, farbe.B);

            return Bewegung.Gefroren(new RadialGradientBrush(new GradientStopCollection
            {
                new(farbe, 0), new(farbe, 0.25), new(schein, 0.45), new(aus, 1),
            }));
        }

        private sealed record Stueck(double X, double Start, double Laufzeit, double Pendel, double Drehung, double Groesse, Brush Farbe);
    }
}
