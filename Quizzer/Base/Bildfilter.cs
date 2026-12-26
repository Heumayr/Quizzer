using Quizzer.DataModels.Enumerations;
using SkiaSharp;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Quizzer.Base
{
    /// <summary>Rechnet aus einem Bild ein weichgezeichnetes, farbloses oder umgekehrtes - für die Aufdeckfrage (M78).</summary>
    internal static class Bildfilter
    {
        /// <summary>So breit ist das weichgezeichnete Bild bei Radius 1 (ganze Bildbreite) - bei jeder Stärke bleibt die Weichzeichnung vier Bildpunkte fein.</summary>
        private const double Feinheit = 12;

        /// <summary>
        /// Zeichnet weich. Gerechnet wird auf einem verkleinerten Bild: was die Weichzeichnung übrig lässt, passt dort hinein, und
        /// das Ergebnis hängt nicht an der Größe der Anzeige. <c>BlurEffect</c> kann beides nicht - er endet bei 100 Punkten Radius
        /// (gemessen 2026-12-26), der Beamer zeigte dadurch bei großer Stärke mehr als der Editor. Am Bildrand bleibt es deckend.
        /// </summary>
        /// <param name="radius">Der Radius als Anteil der Bildbreite.</param>
        internal static BitmapSource Weich(BitmapSource quelle, double radius)
        {
            if (radius <= 0)
                return quelle;

            var breite = Math.Clamp((int)Math.Round(Feinheit / radius), 16, Math.Min(quelle.PixelWidth, 1920));
            var klein = Verkleinert(quelle, breite);
            var sigma = (float)(radius * klein.PixelWidth / 3);

            var (punkte, zeile) = Lies(klein);
            var info = new SKImageInfo(klein.PixelWidth, klein.PixelHeight, SKColorType.Bgra8888, SKAlphaType.Premul);

            using var vorher = new SKBitmap(info);
            System.Runtime.InteropServices.Marshal.Copy(punkte, 0, vorher.GetPixels(), punkte.Length);

            using var nachher = new SKBitmap(info);
            using (var flaeche = new SKCanvas(nachher))
            using (var filter = SKImageFilter.CreateBlur(sigma, sigma, SKShaderTileMode.Clamp))
            using (var farbe = new SKPaint { ImageFilter = filter })
            {
                flaeche.Clear(SKColors.Transparent);
                flaeche.DrawBitmap(vorher, 0, 0, farbe);
            }

            System.Runtime.InteropServices.Marshal.Copy(nachher.GetPixels(), punkte, 0, punkte.Length);

            return Baue(klein.PixelWidth, klein.PixelHeight, punkte, zeile);
        }

        /// <summary>Schwarzweiß oder umgekehrte Farben; die Durchsichtigkeit bleibt.</summary>
        internal static BitmapSource Faerbe(BitmapSource quelle, RevealTint farbe)
        {
            if (farbe == RevealTint.None)
                return quelle;

            var (punkte, zeile) = Lies(quelle);

            for (var i = 0; i + 3 < punkte.Length; i += 4)
            {
                if (farbe == RevealTint.Gray)
                {
                    punkte[i] = punkte[i + 1] = punkte[i + 2] = (byte)((punkte[i] * 29 + punkte[i + 1] * 150 + punkte[i + 2] * 77) >> 8);
                    continue;
                }

                // Die Farben sind mit der Deckkraft malgenommen - umgekehrt wird deshalb gegen sie, nicht gegen 255.
                var deckkraft = punkte[i + 3];
                punkte[i] = (byte)(deckkraft - punkte[i]);
                punkte[i + 1] = (byte)(deckkraft - punkte[i + 1]);
                punkte[i + 2] = (byte)(deckkraft - punkte[i + 2]);
            }

            return Baue(quelle.PixelWidth, quelle.PixelHeight, punkte, zeile);
        }

        /// <summary>
        /// Rechnet das Bild kleiner; jeder neue Bildpunkt ist der Durchschnitt aller, die er ersetzt. <c>TransformedBitmap</c> greift
        /// bei starkem Verkleinern einzelne Punkte heraus - im Raster standen dann schwarze und weiße Klötzchen ohne Zusammenhang.
        /// </summary>
        internal static BitmapSource Verkleinert(BitmapSource quelle, int breite)
        {
            if (breite >= quelle.PixelWidth)
                return quelle;

            var hoehe = Math.Max(1, (int)Math.Round((double)quelle.PixelHeight * breite / quelle.PixelWidth));
            var (punkte, zeile) = Lies(quelle);
            var klein = new byte[breite * 4 * hoehe];

            Parallel.For(0, hoehe, y =>
            {
                var oben = (int)((long)y * quelle.PixelHeight / hoehe);
                var unten = Math.Max(oben + 1, (int)((long)(y + 1) * quelle.PixelHeight / hoehe));

                for (var x = 0; x < breite; x++)
                {
                    var links = (int)((long)x * quelle.PixelWidth / breite);
                    var rechts = Math.Max(links + 1, (int)((long)(x + 1) * quelle.PixelWidth / breite));
                    long b = 0, g = 0, r = 0, a = 0;

                    for (var v = oben; v < unten; v++)
                    {
                        for (var i = v * zeile + links * 4; i < v * zeile + rechts * 4; i += 4)
                        {
                            b += punkte[i];
                            g += punkte[i + 1];
                            r += punkte[i + 2];
                            a += punkte[i + 3];
                        }
                    }

                    var anzahl = (long)(unten - oben) * (rechts - links);
                    var ziel = (y * breite + x) * 4;
                    klein[ziel] = (byte)(b / anzahl);
                    klein[ziel + 1] = (byte)(g / anzahl);
                    klein[ziel + 2] = (byte)(r / anzahl);
                    klein[ziel + 3] = (byte)(a / anzahl);
                }
            });

            return Baue(breite, hoehe, klein, breite * 4);
        }

        private static (byte[] Punkte, int Zeile) Lies(BitmapSource quelle)
        {
            var bild = quelle.Format == PixelFormats.Pbgra32 ? quelle : new FormatConvertedBitmap(quelle, PixelFormats.Pbgra32, null, 0);
            var zeile = bild.PixelWidth * 4;
            var punkte = new byte[zeile * bild.PixelHeight];

            bild.CopyPixels(Int32Rect.Empty, punkte, zeile, 0);

            return (punkte, zeile);
        }

        private static BitmapSource Baue(int breite, int hoehe, byte[] punkte, int zeile)
        {
            var bild = BitmapSource.Create(breite, hoehe, 96, 96, PixelFormats.Pbgra32, null, punkte, zeile);

            bild.Freeze();

            return bild;
        }
    }
}
