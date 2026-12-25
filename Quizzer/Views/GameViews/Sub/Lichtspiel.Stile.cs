using Quizzer.Base;
using System.Windows;
using System.Windows.Media;

namespace Quizzer.Views.GameViews.Sub
{
    /// <summary>Wie das Licht je Animationsstil aussieht. <c>seit</c>: Sekunden ab dem Auftritt des Siegers, <c>licht</c>: 0 bis 1.</summary>
    public sealed partial class Lichtspiel
    {
        private static readonly Color Ember = Color.FromRgb(0xFF, 0x7A, 0x1A);
        private static readonly Color Flammengelb = Color.FromRgb(0xFF, 0xA8, 0x36);
        private static readonly Color Glutrot = Color.FromRgb(0xD9, 0x2A, 0x08);
        private static readonly Color Sonnengelb = Color.FromRgb(0xFF, 0xD5, 0x4A);
        private static readonly Color Rosa = Color.FromRgb(0xFF, 0x6B, 0x9D);
        private static readonly Color Cyan = Color.FromRgb(0x00, 0xF0, 0xFF);
        private static readonly Color Magenta = Color.FromRgb(0xFF, 0x2B, 0xD6);
        private static readonly Color Gold = Color.FromRgb(0xF0, 0xD0, 0x80);

        // --- Dark Fantasy: Lichtsaeulen von oben wie auf der Siegerkarte, von unten Feuerschein ---

        private void Feuerschein(DrawingContext dc, double seit, double licht)
        {
            var quelle = new Point(ActualWidth / 2, -ActualHeight * 0.1);

            for (var i = 0; i < 9; i++)
            {
                var winkel = 90 + (i - 4) * 16 + 5 * Math.Sin(seit * 0.31 + i * 1.7);
                var staerke = 0.5 + 0.35 * Math.Sin(seit * (0.6 + i % 4 * 0.21) + i * 2.3);
                Strahl(dc, quelle, winkel, 6 + i % 3 * 3, ActualHeight * 1.3, i % 3 == 1 ? Flammengelb : Ember, staerke * licht);
            }

            Schein(dc, quelle, ActualWidth * 0.34, ActualHeight * 0.6, Flammengelb, 0.8 * licht);
            Glut(dc, seit, licht);
            Blitz(dc, new Point(ActualWidth / 2, ActualHeight * 0.32), Flammengelb, seit);
        }

        /// <summary>Feuerschein am Boden, an den Raendern hoeher als in der Mitte; er flackert langsam und nie im Takt.</summary>
        private void Glut(DrawingContext dc, double zeit, double staerke) => Glut(dc, zeit, staerke, Ember, Glutrot);

        private void Glut(DrawingContext dc, double zeit, double staerke, Color eine, Color andere)
        {
            for (var i = 0; i < 7; i++)
            {
                var flackern = 0.5 + 0.28 * Math.Sin(zeit * (0.9 + i * 0.13) + i * 1.9) + 0.22 * Math.Sin(zeit * (2.1 + i * 0.19) + i * 3.1);
                var rand = Math.Abs(i - 3) / 3.0;
                var mitte = new Point(ActualWidth * (i / 6.0), ActualHeight * 1.04);

                Schein(dc, mitte, ActualWidth * 0.2, ActualHeight * (0.2 + 0.2 * rand) * (0.85 + 0.3 * flackern),
                    i % 2 == 0 ? eine : andere, (0.35 + 0.4 * flackern) * staerke);
            }
        }

        // --- Party: ein drehender Strahlenkranz hinter dem Sieger ---

        private void Sonne(DrawingContext dc, double seit, double licht)
        {
            var mitte = new Point(ActualWidth / 2, ActualHeight * 0.34);
            var weit = Math.Max(ActualWidth, ActualHeight);

            // Der Kranz oeffnet sich mit Schwung und dreht dann gemaechlich weiter.
            var drehung = seit * 9 + 60 * (1 - licht);

            for (var i = 0; i < 14; i++)
                Strahl(dc, mitte, drehung + i * 360 / 14.0, 6.4, weit * (0.2 + 0.8 * licht), i % 2 == 0 ? Sonnengelb : Rosa, 0.42 * licht, weich: false);

            Schein(dc, mitte, weit * 0.24, weit * 0.24, Colors.White, 0.5 * licht);
            Blitz(dc, mitte, Colors.White, seit);
        }

        // --- Neon: Rahmen laufen aus der Tiefe nach aussen, darunter ein Gitterboden ---

        private void Leuchtroehren(DrawingContext dc, double seit, double licht)
        {
            var mitte = new Point(ActualWidth / 2, ActualHeight * 0.36);
            var horizont = ActualHeight * 0.66;

            for (var i = 0; i < 5; i++)
            {
                var lauf = (seit * 0.22 + i / 5.0) % 1;
                var gross = 0.12 + lauf * lauf * 1.2;
                var rahmen = new Rect(mitte.X - ActualWidth * gross / 2, mitte.Y - ActualHeight * gross / 2, ActualWidth * gross, ActualHeight * gross);
                Roehre(dc, i % 2 == 0 ? Cyan : Magenta, Math.Sin(lauf * Math.PI) * licht, s => dc.DrawRectangle(null, s, rahmen));
            }

            for (var i = 0; i <= 16; i++)
            {
                var x = (i - 8) / 8.0;
                Roehre(dc, Magenta, 0.4 * licht, s => dc.DrawLine(s,
                    new Point(mitte.X + x * ActualWidth * 0.5, horizont), new Point(mitte.X + x * ActualWidth * 2.2, ActualHeight)));
            }

            for (var i = 0; i < 7; i++)
            {
                var tiefe = (i + seit * 0.6 % 1) / 7;
                var y = horizont + (ActualHeight - horizont) * tiefe * tiefe;
                Roehre(dc, Magenta, (0.15 + 0.5 * tiefe) * licht, s => dc.DrawLine(s, new Point(0, y), new Point(ActualWidth, y)));
            }

            Schein(dc, new Point(mitte.X, horizont), ActualWidth * 0.6, ActualHeight * 0.12, Cyan, 0.4 * licht);
            Blitz(dc, mitte, Cyan, seit);
        }

        /// <summary>Eine Linie mit Leuchtschein: breit und blass, darauf schmal und hell.</summary>
        private void Roehre(DrawingContext dc, Color farbe, double staerke, Action<Pen> zeichne)
        {
            var dick = Math.Max(1, ActualHeight / 360);

            zeichne(new Pen(Fuellung(farbe, 0.22 * staerke), dick * 5));
            zeichne(new Pen(Fuellung(farbe, staerke), dick));
        }

        // --- Elegant: ein Scheinwerfer sucht den Sieger und bleibt stehen ---

        private void Scheinwerfer(DrawingContext dc, double seit, double licht)
        {
            var quelle = new Point(ActualWidth / 2, -ActualHeight * 0.15);
            var suche = 20 * (1 - Weich(seit / 1.8));
            var atem = 1 + 0.08 * Math.Sin(seit * 0.7);

            Strahl(dc, quelle, 90 - suche, 24, ActualHeight * 1.3, Gold, 0.6 * licht * atem);
            Strahl(dc, quelle, 90 + suche, 15, ActualHeight * 1.3, Gold, 0.6 * licht * atem);
            Schein(dc, new Point(ActualWidth / 2, ActualHeight * 0.98), ActualWidth * 0.42, ActualHeight * 0.12, Gold, 0.45 * licht);
        }

        // --- Bausteine ---

        /// <summary>Ein Keil aus Licht ab <paramref name="von"/>, der mit der Entfernung vergeht; Winkel in Grad, 90 zeigt nach unten.</summary>
        private static void Strahl(DrawingContext dc, Point von, double winkel, double halbeBreite, double laenge, Color farbe, double staerke, bool weich = true)
        {
            if (staerke <= 0.01)
                return;

            var lagen = weich ? 6 : 1;
            staerke /= weich ? 4 : 1;

            var fuellung = new RadialGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute, Center = von, GradientOrigin = von, RadiusX = laenge, RadiusY = laenge,
                GradientStops = { new(Mit(farbe, staerke), 0), new(Mit(farbe, staerke * 0.55), 0.45), new(Mit(farbe, 0), 1) },
            };

            fuellung.Freeze();

            // Weich heisst: mehrere immer schmalere Keile uebereinander. Ein Weichzeichner ueber das ganze Bild kostete je Bild mehr.
            for (var lage = 1; lage <= lagen; lage++)
            {
                var halb = halbeBreite * lage / lagen;
                var form = new StreamGeometry();

                using (var g = form.Open())
                {
                    g.BeginFigure(von, true, true);
                    g.LineTo(Ziel(winkel - halb), false, false);
                    g.LineTo(Ziel(winkel + halb), false, false);
                }

                form.Freeze();
                dc.DrawGeometry(fuellung, null, form);
            }

            Point Ziel(double grad) => von + laenge * new Vector(Math.Cos(grad * Math.PI / 180), Math.Sin(grad * Math.PI / 180));
        }

        private static void Schein(DrawingContext dc, Point mitte, double breit, double hoch, Color farbe, double staerke)
        {
            if (staerke <= 0.01)
                return;

            var fuellung = new RadialGradientBrush
            {
                GradientStops = { new(Mit(farbe, staerke), 0), new(Mit(farbe, staerke * 0.45), 0.4), new(Mit(farbe, 0), 1) },
            };

            dc.DrawEllipse(Bewegung.Gefroren(fuellung), null, mitte, breit, hoch);
        }

        /// <summary>Der Augenblick, in dem der Sieger erscheint: einmal hell, nach einer halben Sekunde vorbei.</summary>
        private void Blitz(DrawingContext dc, Point mitte, Color farbe, double seit)
        {
            var staerke = Math.Min(seit / 0.12, 1) * Math.Exp(-seit * 4.5);
            Schein(dc, mitte, ActualWidth * (0.4 + seit), ActualHeight * (0.5 + seit), farbe, staerke);
        }

        private void Voll(DrawingContext dc, Color farbe, double staerke) =>
            dc.DrawRectangle(Fuellung(farbe, staerke), null, new Rect(0, 0, ActualWidth, ActualHeight));

        private static Brush Fuellung(Color farbe, double staerke) => Bewegung.Gefroren(new SolidColorBrush(Mit(farbe, staerke)));

        private static Color Mit(Color farbe, double staerke) =>
            Color.FromArgb((byte)(255 * Math.Clamp(staerke, 0, 1)), farbe.R, farbe.G, farbe.B);
    }
}
