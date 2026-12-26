using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Quizzer.Views.GameViews.QuestionViews.Typed
{
    /// <summary>Was vom Bild gerade zu sehen ist - die Einstellungen der Frage samt dem, was die Spielleitung von Hand geändert hat.</summary>
    internal sealed record Aufdeckzustand
    {
        public required RevealMode Mode { get; init; }

        /// <summary>Die Stärke von Unschärfe und Raster, bezogen auf <see cref="RevealAreas.Bezugsbreite"/>.</summary>
        public required double Staerke { get; init; }

        public required RevealOptions Optionen { get; init; }

        /// <summary>Wie viel noch verschleiert ist, 0 bis 1.</summary>
        public double Anteil { get; init; }

        /// <summary>Die Flächen, die noch liegen, mit ihrer Stelle in der Liste der Frage.</summary>
        public IReadOnlyList<(int Nummer, RevealArea Flaeche)> Verdeckt { get; init; } = [];

        public double FokusX { get; init; } = 0.5;

        public double FokusY { get; init; } = 0.5;

        /// <summary>Das ganze Bild ist weg.</summary>
        public bool Ausgeblendet { get; init; }

        /// <summary>Die Auflösung steht: nichts verschleiert, echte Farben.</summary>
        public bool Aufgeloest { get; init; }

        /// <summary>Nur für die Spielleitung: Ränder und Schrittnummern an den Flächen, das Dunkel um den Lichtkegel durchscheinend.</summary>
        public bool MitHilfen { get; init; }

        internal static Aufdeckzustand Aus(RevealQuestion frage) => new()
        {
            Mode = frage.Mode,
            Staerke = frage.BlurStart,
            Optionen = RevealOptions.Parse(frage.OptionsJson),
        };
    }

    /// <summary>
    /// Das Bild einer Aufdeckfrage - <b>dieselbe Zeichnung für Beamer, Fragefenster und Editor</b>. Eine Vorschau, die anders aussieht
    /// als der Abend, ist keine. Gerechnet wird in <see cref="RevealProgress"/> und <see cref="RevealAreas"/>.
    /// </summary>
    internal sealed class Aufdeckbild : Grid
    {
        /// <summary>Von hier aus wird gerastert und weichgezeichnet - vom vollen Foto aus stockte die fließende Automatik.</summary>
        private const int Arbeitsbreite = 1280;

        private readonly Grid ausschnitt = new();
        private readonly Image bild = new() { Stretch = Stretch.Fill };
        private readonly Image decke = new() { Stretch = Stretch.Fill };
        private readonly Canvas flaechen = new() { IsHitTestVisible = false };

        private BitmapSource? quelle;
        private BitmapSource? gefaerbt;
        private BitmapSource? arbeitsbild;
        private RevealTint farbe;
        private (RevealMode Art, double Staerke, BitmapSource Von, BitmapSource Bild)? gerechnet;
        private Aufdeckzustand? zustand;
        private IReadOnlyList<(int Nummer, RevealArea Flaeche)>? zuletztVerdeckt;

        public Aufdeckbild()
        {
            ClipToBounds = true;
            Background = Brushes.Transparent;

            ausschnitt.Children.Add(bild);
            ausschnitt.Children.Add(decke);
            Children.Add(ausschnitt);
            Children.Add(flaechen);

            SizeChanged += (_, _) => Zeichne();
        }

        /// <summary>Das Bild in voller Auflösung.</summary>
        internal BitmapSource? Quelle
        {
            get => quelle;
            set
            {
                if (ReferenceEquals(quelle, value))
                    return;

                quelle = value;
                gefaerbt = null;
                gerechnet = null;
                zuletztVerdeckt = null;
                Zeichne();
            }
        }

        internal void Zeige(Aufdeckzustand neu)
        {
            zustand = neu;
            Zeichne();
        }

        /// <summary>Wo das Bild liegt: mittig, mit Rand oben und unten oder links und rechts.</summary>
        internal Bildlage? Lage
        {
            get
            {
                if (quelle == null || ActualWidth <= 0 || ActualHeight <= 0)
                    return null;

                var faktor = Math.Min(ActualWidth / quelle.PixelWidth, ActualHeight / quelle.PixelHeight);
                var breite = quelle.PixelWidth * faktor;
                var hoehe = quelle.PixelHeight * faktor;

                return new((ActualWidth - breite) / 2, (ActualHeight - hoehe) / 2, breite, hoehe);
            }
        }

        /// <summary>Welche Stelle des Bildes unter einem Punkt der Anzeige liegt, als Anteil; <c>null</c> neben dem Bild.</summary>
        internal (double X, double Y)? StelleBei(Point punkt)
        {
            if (Lage is not { } lage || zustand is not { } z)
                return null;

            var x = (punkt.X - lage.Links) / lage.Breite;
            var y = (punkt.Y - lage.Oben) / lage.Hoehe;

            if (x < 0 || x > 1 || y < 0 || y > 1)
                return null;

            var blick = Blick(z);

            return (blick.X + x * blick.Size, blick.Y + y * blick.Size);
        }

        private static RevealViewport Blick(Aufdeckzustand z)
            => z is { Mode: RevealMode.Zoom, Aufgeloest: false }
                ? RevealProgress.Viewport(z.Optionen.ZoomFactor, z.Anteil, z.FokusX, z.FokusY)
                : new(0, 0, 1);

        private void Zeichne()
        {
            flaechen.Children.Clear();
            decke.Source = null;

            if (quelle == null || zustand is not { } z || Lage is not { } lage)
            {
                bild.Source = null;
                return;
            }

            if (z.Ausgeblendet)
            {
                bild.Source = null;
                return;
            }

            WaehleFarbe(z.Aufgeloest ? RevealTint.None : z.Optionen.Tint);

            foreach (var ziel in new[] { bild, decke })
            {
                ziel.Width = lage.Breite;
                ziel.Height = lage.Hoehe;
            }

            ausschnitt.Clip = new RectangleGeometry(new Rect(lage.Links, lage.Oben, lage.Breite, lage.Hoehe));

            var blick = Blick(z);
            bild.RenderTransform = blick.Size >= 1
                ? Transform.Identity
                : new MatrixTransform(1 / blick.Size, 0, 0, 1 / blick.Size,
                    -blick.X * lage.Breite / blick.Size, -blick.Y * lage.Hoehe / blick.Size);

            var schleier = z.Mode is RevealMode.Blur or RevealMode.Pixelate ? z.Staerke * z.Anteil : 0;
            Lege(bild, z.Mode, schleier);

            if (z.Mode == RevealMode.Areas)
                ZeichneFlaechen(z, lage);
            else if (z.Mode == RevealMode.Spotlight)
                ZeichneDunkel(z, lage);
        }

        private void WaehleFarbe(RevealTint neu)
        {
            if (gefaerbt != null && farbe == neu)
                return;

            farbe = neu;
            gefaerbt = Bildfilter.Faerbe(quelle!, neu);
            arbeitsbild = Bildfilter.Verkleinert(gefaerbt, Arbeitsbreite);
        }

        /// <summary>
        /// Legt das Bild verschleiert ins Ziel. Die Stärke ist ein Anteil der Bildbreite (F13), damit Editor, Fragefenster und Beamer
        /// gleich viel preisgeben.
        /// </summary>
        private void Lege(Image ziel, RevealMode art, double staerke)
        {
            var gezeigt = gefaerbt!;

            if (staerke > 0)
            {
                // Beim fließenden Lauf kommt derselbe Wert oft mehrmals hintereinander.
                if (gerechnet is not { } alt || alt.Art != art || alt.Staerke != staerke || !ReferenceEquals(alt.Von, gefaerbt))
                {
                    var bloecke = RevealAreas.Bezugsbreite / staerke;
                    var von = bloecke < Arbeitsbreite / 2 ? arbeitsbild! : gefaerbt!;

                    alt = (art, staerke, gefaerbt!, art == RevealMode.Pixelate
                        ? Bildraster.Rastere(von, staerke, RevealAreas.Bezugsbreite)!
                        : Bildfilter.Weich(von, staerke / RevealAreas.Bezugsbreite));
                    gerechnet = alt;
                }

                gezeigt = alt.Bild;
            }

            var raster = staerke > 0 && art == RevealMode.Pixelate && gezeigt.PixelWidth < gefaerbt!.PixelWidth;

            RenderOptions.SetBitmapScalingMode(ziel, raster ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);
            ziel.Source = gezeigt;
        }

        private void ZeichneFlaechen(Aufdeckzustand z, Bildlage lage)
        {
            if (z.Optionen.Cover == RevealCover.Black || z.Aufgeloest)
            {
                foreach (var (_, flaeche) in z.Verdeckt)
                    flaechen.Children.Add(Vieleck(flaeche, lage));
            }
            else if (z.Verdeckt.Count > 0)
            {
                Lege(decke, z.Optionen.Cover == RevealCover.Blur ? RevealMode.Blur : RevealMode.Pixelate, Math.Max(z.Staerke, 1));

                // Die Decke ist ein zweites Bild genau über dem ersten; ihr Ursprung ist die Bildecke.
                var form = new GeometryGroup { FillRule = FillRule.Nonzero };
                var amBild = new Bildlage(0, 0, lage.Breite, lage.Hoehe);

                foreach (var (_, flaeche) in z.Verdeckt)
                    form.Children.Add(Form(flaeche, amBild));

                decke.Clip = form;
            }

            if (z.MitHilfen)
            {
                foreach (var (nummer, flaeche) in z.Verdeckt)
                    ZeichneHilfe(RevealAreas.SchrittVon(flaeche, nummer) + 1, flaeche, lage);
            }

            BlendeGefalleneAus(z, lage);
        }

        private void ZeichneHilfe(int schritt, RevealArea flaeche, Bildlage lage)
        {
            var rand = Vieleck(flaeche, lage);
            rand.Fill = null;
            rand.Stroke = Brushes.Wheat;
            rand.StrokeThickness = 0.75;
            rand.Opacity = 0.6;
            flaechen.Children.Add(rand);

            var ecken = RevealFormen.EckenAnzeige(flaeche, lage);
            var nummer = new TextBlock
            {
                Text = schritt.ToString(),
                Foreground = Brushes.Wheat,
                FontSize = 14,
                Width = 40,
                TextAlignment = TextAlignment.Center,
            };

            Canvas.SetLeft(nummer, ecken.Average(e => e.X) - 20);
            Canvas.SetTop(nummer, ecken.Average(e => e.Y) - 10);
            flaechen.Children.Add(nummer);
        }

        /// <summary>
        /// Die Flächen, die gerade gefallen sind, blenden kurz aus, statt schlagartig zu verschwinden - so sieht jeder, wo aufgedeckt
        /// wurde. Verglichen wird mit der letzten Zeichnung: eine Größenänderung blendet nichts noch einmal aus.
        /// </summary>
        private void BlendeGefalleneAus(Aufdeckzustand z, Bildlage lage)
        {
            var vorher = zuletztVerdeckt;
            zuletztVerdeckt = z.Verdeckt;

            if (vorher == null || !Bewegung.Aktiv || z.Optionen.Cover != RevealCover.Black)
                return;

            var liegen = z.Verdeckt.Select(v => v.Nummer).ToHashSet();

            foreach (var (_, flaeche) in vorher.Where(v => !liegen.Contains(v.Nummer)))
            {
                var fallend = Vieleck(flaeche, lage);
                flaechen.Children.Add(fallend);

                fallend.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(450))
                {
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn },
                });
            }
        }

        private static Polygon Vieleck(RevealArea flaeche, Bildlage lage)
        {
            var vieleck = new Polygon { Fill = Brushes.Black, IsHitTestVisible = false };

            foreach (var (x, y) in RevealFormen.EckenAnzeige(flaeche, lage))
                vieleck.Points.Add(new Point(x, y));

            // Zwischen zwei geglätteten Kacheln schiene sonst ein heller Strich des Bildes durch.
            if (flaeche.Corners == null)
                RenderOptions.SetEdgeMode(vieleck, EdgeMode.Aliased);

            return vieleck;
        }

        private static StreamGeometry Form(RevealArea flaeche, Bildlage lage)
        {
            var ecken = RevealFormen.EckenAnzeige(flaeche, lage).Select(e => new Point(e.X, e.Y)).ToList();
            var form = new StreamGeometry { FillRule = FillRule.Nonzero };

            using (var stift = form.Open())
            {
                stift.BeginFigure(ecken[0], isFilled: true, isClosed: true);
                stift.PolyLineTo(ecken[1..], isStroked: false, isSmoothJoin: false);
            }

            form.Freeze();

            return form;
        }

        private void ZeichneDunkel(Aufdeckzustand z, Bildlage lage)
        {
            var radius = z.Aufgeloest ? null
                : RevealProgress.LightRadius(z.Optionen.LightRadius, z.Anteil, z.FokusX, z.FokusY, lage.Hoehe / lage.Breite);

            if (radius is not { } r)
                return;

            var mitte = new Point(z.FokusX * lage.Breite, z.FokusY * lage.Hoehe);

            var dunkel = new Rectangle
            {
                Width = lage.Breite,
                Height = lage.Hoehe,
                Opacity = z.MitHilfen ? 0.75 : 1,
                Fill = new RadialGradientBrush
                {
                    MappingMode = BrushMappingMode.Absolute,
                    Center = mitte,
                    GradientOrigin = mitte,
                    RadiusX = r * lage.Breite,
                    RadiusY = r * lage.Breite,
                    // Durchsichtiges Schwarz, nicht Colors.Transparent: das ist durchsichtiges Weiß und gäbe einen grauen Ring.
                    GradientStops = [new(Color.FromArgb(0, 0, 0, 0), 0), new(Color.FromArgb(0, 0, 0, 0), 0.88), new(Colors.Black, 1)],
                },
            };

            Canvas.SetLeft(dunkel, lage.Links);
            Canvas.SetTop(dunkel, lage.Oben);
            flaechen.Children.Add(dunkel);
        }
    }
}
