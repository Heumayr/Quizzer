using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using System.Windows;
using System.Windows.Media;

namespace Quizzer.Views.GameViews.Sub
{
    /// <summary>
    /// Das Licht der beiden mitgelieferten Designs Schattenriss und Sternenkathedrale; Bausteine und Regeln wie in
    /// <c>Lichtspiel.Stile.cs</c>.
    /// </summary>
    public sealed partial class Lichtspiel
    {
        private static readonly Color Rissrot = Color.FromRgb(0xFF, 0x20, 0x44);
        private static readonly Color Violett = Color.FromRgb(0x78, 0x2C, 0xE0);
        private static readonly Color Weissglut = Color.FromRgb(0xFF, 0xD4, 0xE0);
        private static readonly Color Abgrund = Color.FromRgb(0x10, 0x02, 0x0A);
        private static readonly Color Kerzenlicht = Color.FromRgb(0xFF, 0xB0, 0x4A);
        private static readonly Color Altgold = Color.FromRgb(0xE2, 0xA8, 0x48);
        private static readonly Color Lichtgold = Color.FromRgb(0xFF, 0xEC, 0xBE);
        private static readonly Color Torrot = Color.FromRgb(0x36, 0x08, 0x0E);
        private static readonly Color Torschatten = Color.FromRgb(0x12, 0x04, 0x08);

        private static bool HatGlut(AnimationScheme stil) =>
            stil is AnimationScheme.DarkFantasy or AnimationScheme.ShadowRift or AnimationScheme.StarCathedral;

        /// <summary>Das ruhige Licht hinter dem Spielfeld, je Stil in seiner Farbe.</summary>
        private void Grundglut(DrawingContext dc, double zeit, double staerke)
        {
            switch (schema)
            {
                case AnimationScheme.ShadowRift: Glut(dc, zeit * 0.6, 0.26 * staerke, Violett, Rissrot); break;
                case AnimationScheme.StarCathedral: Glut(dc, zeit, 0.2 * staerke, Kerzenlicht, Altgold); break;
                default: Glut(dc, zeit, 0.3 * staerke); break;
            }
        }

        // --- Schattenriss: hinter dem Sieger reisst ein Spalt auf, von ihm laufen Risse nach aussen ---

        /// <summary>Halbe Breite und Versatz der Mitte je Stufe von oben nach unten, als Anteil der Breite. Fest gewuerfelt, damit nichts zittert.</summary>
        private static readonly (double Mitte, double Links, double Rechts)[] Spaltform = WuerfleSpalt();

        private static readonly Point[][] Seitenrisse = WuerfleSeitenrisse();

        private static (double, double, double)[] WuerfleSpalt()
        {
            var wuerfel = new Random(41);
            var mitte = 0.0;

            return Enumerable.Range(0, 27).Select(i =>
            {
                mitte = mitte * 0.85 + (wuerfel.NextDouble() - 0.5) * 0.035;
                var bauch = Math.Sin(Math.PI * (0.08 + 0.84 * i / 26.0));
                return (mitte, bauch * (0.1 + 0.05 * wuerfel.NextDouble()), bauch * (0.1 + 0.05 * wuerfel.NextDouble()));
            }).ToArray();
        }

        /// <summary>Zehn Zickzacklinien, abwechselnd nach links und rechts; Punkte als Anteil von Breite und Hoehe, ab dem Rand des Spalts.</summary>
        private static Point[][] WuerfleSeitenrisse()
        {
            var wuerfel = new Random(7);

            return Enumerable.Range(0, 10).Select(i =>
            {
                var seite = i % 2 == 0 ? -1 : 1;
                var ort = new Point(0, 0.12 + 0.08 * i);
                var steigung = (wuerfel.NextDouble() - 0.5) * 0.12;
                var punkte = new List<Point> { ort };

                for (var k = 0; k < 16; k++)
                {
                    ort += new Vector(seite * (0.008 + 0.028 * wuerfel.NextDouble()), steigung * 0.4 + (wuerfel.NextDouble() - 0.5) * 0.065);
                    punkte.Add(ort);
                }

                return punkte.ToArray();
            }).ToArray();
        }

        private void Spalt(DrawingContext dc, double seit, double licht)
        {
            var mitte = ActualWidth / 2;

            // Mit einem Ruck auf, dann atmet er langsam.
            var auf = 1 - Math.Pow(1 - Math.Clamp(seit / 0.55, 0, 1), 4);
            var weite = auf * (1 + 0.07 * Math.Sin(seit * 0.9));
            var puls = 0.85 + 0.15 * Math.Sin(seit * 1.3);

            Schein(dc, new Point(mitte, ActualHeight * 0.45), ActualWidth * 0.52, ActualHeight * 0.95, Violett, 0.3 * licht * puls);
            Schein(dc, new Point(mitte, ActualHeight * 0.45), ActualWidth * 0.3, ActualHeight * 0.8, Rissrot, 0.5 * licht * puls);

            for (var i = 0; i < Seitenrisse.Length; i++)
                Seitenriss(dc, Seitenrisse[i], Math.Clamp((seit - 0.25 - 0.06 * i) / 0.7, 0, 1), (0.55 + 0.35 * Math.Sin(seit * 0.8 + i * 1.7)) * licht);

            // Von aussen nach innen: Glut, heller Rand, Abgrund.
            dc.DrawGeometry(Fuellung(Rissrot, 0.4 * licht), null, Spaltgeometrie(weite * 1.14));
            dc.DrawGeometry(Fuellung(Rissrot, 0.85 * licht), null, Spaltgeometrie(weite * 1.05));
            dc.DrawGeometry(Fuellung(Abgrund, licht), new Pen(Fuellung(Weissglut, licht * puls), Math.Max(1.5, ActualHeight / 260)), Spaltgeometrie(weite));
            Schein(dc, new Point(mitte, ActualHeight * 0.62), ActualWidth * 0.1, ActualHeight * 0.42, Rissrot, 0.4 * licht * puls);

            Glut(dc, seit * 0.7, 0.8 * licht, Violett, Rissrot);
            Blitz(dc, new Point(mitte, ActualHeight * 0.4), Rissrot, seit);
        }

        private StreamGeometry Spaltgeometrie(double weite)
        {
            var form = new StreamGeometry();
            var letzte = Spaltform.Length - 1;

            Point Ort(int i, double seite) => new(
                ActualWidth * (0.5 + Spaltform[i].Mitte + weite * seite * (seite < 0 ? Spaltform[i].Links : Spaltform[i].Rechts)),
                ActualHeight * (-0.04 + 1.08 * i / letzte));

            using (var g = form.Open())
            {
                g.BeginFigure(Ort(0, -1), true, true);

                for (var i = 1; i <= letzte; i++)
                    g.LineTo(Ort(i, -1), true, false);

                for (var i = letzte; i >= 0; i--)
                    g.LineTo(Ort(i, 1), true, false);
            }

            form.Freeze();
            return form;
        }

        /// <summary>Ein Riss, der bis <paramref name="laenge"/> (0 bis 1) gewachsen ist.</summary>
        private void Seitenriss(DrawingContext dc, Point[] punkte, double laenge, double staerke)
        {
            var bis = laenge * (punkte.Length - 1);

            if (bis <= 0)
                return;

            var form = new StreamGeometry();

            using (var g = form.Open())
            {
                g.BeginFigure(Ort(punkte[0]), false, false);

                for (var i = 1; i < punkte.Length && i - 1 < bis; i++)
                    g.LineTo(Ort(punkte[i - 1] + (punkte[i] - punkte[i - 1]) * Math.Min(1, bis - (i - 1))), true, true);
            }

            form.Freeze();
            Roehre(dc, Rissrot, staerke, s => dc.DrawGeometry(null, s, form));

            Point Ort(Point p) => new(ActualWidth * (0.5 + p.X), ActualHeight * p.Y);
        }

        // --- Sternenkathedrale: ein Tor schliesst sich, mit dem Sieger geht es auf; dahinter Fensterrose und Strahlen ---

        /// <summary>Beide Fluegel; <paramref name="zeit"/> ab dem Sichtbarwerden, <paramref name="seit"/> ab dem Sieger.</summary>
        private void Tor(DrawingContext dc, double zeit, double seit, double licht)
        {
            // Ohne Wartezeit (nur ein Platz) steht das Tor von Anfang an geschlossen.
            var zu = Vorlauf <= 0 ? 1 : Weich(zeit / 0.8);
            var offen = seit <= 0 ? 0 : Weich(seit / 1.7);
            var weg = Math.Max(1 - zu, offen);

            if (weg >= 1)
                return;

            var breit = ActualWidth / 2;

            // Durch den Spalt faellt schon Licht, bevor das Tor ganz offen ist.
            if (offen > 0)
                Schein(dc, new Point(breit, ActualHeight * 0.45), ActualWidth * (0.08 + 0.5 * offen), ActualHeight * 0.9, Kerzenlicht, 0.9 * licht);

            Fluegel(dc, new Rect(-breit * weg, 0, breit, ActualHeight), innenRechts: true);
            Fluegel(dc, new Rect(breit + breit * weg, 0, breit, ActualHeight), innenRechts: false);
        }

        private void Fluegel(DrawingContext dc, Rect flaeche, bool innenRechts)
        {
            var strich = Math.Max(1.5, ActualHeight / 300);
            var holz = new LinearGradientBrush(innenRechts ? Torschatten : Torrot, innenRechts ? Torrot : Torschatten, 0);
            var gold = Bewegung.Gefroren(new Pen(Fuellung(Altgold, 0.85), strich));
            var blass = Bewegung.Gefroren(new Pen(Fuellung(Altgold, 0.35), strich));

            dc.DrawRectangle(Bewegung.Gefroren(holz), null, flaeche);

            // Zwei Reihen spitzbogiger Felder.
            for (var spalte = 0; spalte < 2; spalte++)
                for (var reihe = 0; reihe < 2; reihe++)
                {
                    var feld = new Rect(flaeche.X + flaeche.Width * (0.08 + 0.45 * spalte), flaeche.Height * (0.05 + 0.48 * reihe),
                        flaeche.Width * 0.39, flaeche.Height * 0.42);

                    dc.DrawGeometry(Fuellung(Colors.Black, 0.28), gold, Spitzbogen(feld));
                    feld.Inflate(-strich * 5, -strich * 5);
                    dc.DrawGeometry(null, blass, Spitzbogen(feld));
                }

            var kante = innenRechts ? flaeche.Right - strich * 2 : flaeche.Left + strich * 2;
            dc.DrawRectangle(Fuellung(Altgold, 0.95), null, new Rect(kante - strich * 1.5, 0, strich * 3, flaeche.Height));
        }

        private static StreamGeometry Spitzbogen(Rect feld)
        {
            var form = new StreamGeometry();
            var ansatz = feld.Top + feld.Width * 0.8;
            var radius = new Size(feld.Width * 0.89, feld.Width * 0.89);

            using (var g = form.Open())
            {
                g.BeginFigure(feld.BottomLeft, true, true);
                g.LineTo(new Point(feld.Left, ansatz), true, true);
                g.ArcTo(new Point(feld.Left + feld.Width / 2, feld.Top), radius, 0, false, SweepDirection.Clockwise, true, true);
                g.ArcTo(new Point(feld.Right, ansatz), radius, 0, false, SweepDirection.Clockwise, true, true);
                g.LineTo(feld.BottomRight, true, true);
            }

            form.Freeze();
            return form;
        }

        private void Fensterrose(DrawingContext dc, double seit, double licht)
        {
            var mitte = new Point(ActualWidth / 2, ActualHeight * 0.36);
            var weit = Math.Max(ActualWidth, ActualHeight);

            // Das Siegel: die Rose senkt sich auf ihren Platz und dreht dann kaum merklich weiter.
            var gross = ActualHeight * 0.4 * (1.45 - 0.45 * Weich(seit / 1.3));
            var drehung = seit * 2.2;

            for (var i = 0; i < 12; i++)
            {
                var staerke = 0.38 + 0.18 * Math.Sin(seit * (0.4 + i % 4 * 0.13) + i * 2.1);
                Strahl(dc, mitte, drehung + i * 30, i % 2 == 0 ? 7 : 4, weit * 0.85, i % 2 == 0 ? Kerzenlicht : Lichtgold, staerke * licht);
            }

            Schein(dc, mitte, gross * 1.7, gross * 1.7, Kerzenlicht, 0.6 * licht);
            Rose(dc, mitte, gross, drehung, licht);
            Glut(dc, seit, 0.55 * licht, Kerzenlicht, Altgold);
            Blitz(dc, mitte, Lichtgold, seit);
        }

        /// <summary>Zwoelf Blaetter zwischen zwei Ringen, aussen zwoelf Rundfenster - dieselbe Rose wie auf den Texturen.</summary>
        private void Rose(DrawingContext dc, Point mitte, double r, double drehung, double licht)
        {
            var stift = new Pen(Fuellung(Lichtgold, 0.85 * licht), Math.Max(1.5, ActualHeight / 280));
            var glas = Fuellung(Kerzenlicht, 0.3 * licht);
            var rund = Fuellung(Altgold, 0.2 * licht);

            stift.Freeze();
            dc.DrawEllipse(null, stift, mitte, r, r);
            dc.DrawEllipse(null, stift, mitte, r * 0.64, r * 0.64);
            dc.DrawEllipse(glas, stift, mitte, r * 0.18, r * 0.18);

            for (var i = 0; i < 12; i++)
            {
                var winkel = drehung + i * 30;
                var blatt = new StreamGeometry();

                using (var g = blatt.Open())
                {
                    g.BeginFigure(Ort(winkel, 0.22), true, true);
                    g.QuadraticBezierTo(Ort(winkel - 17, 0.44), Ort(winkel, 0.61), true, true);
                    g.QuadraticBezierTo(Ort(winkel + 17, 0.44), Ort(winkel, 0.22), true, true);
                }

                blatt.Freeze();
                dc.DrawGeometry(glas, stift, blatt);
                dc.DrawEllipse(rund, stift, Ort(winkel + 15, 0.82), r * 0.14, r * 0.14);
            }

            Point Ort(double grad, double anteil) =>
                mitte + r * anteil * new Vector(Math.Cos(grad * Math.PI / 180), Math.Sin(grad * Math.PI / 180));
        }
    }
}
