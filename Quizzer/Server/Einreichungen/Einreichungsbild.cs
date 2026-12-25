using SkiaSharp;

namespace Quizzer.Server.Einreichungen
{
    /// <summary>
    /// Bereitet ein eingereichtes Bild auf (M51, Nr. 14): aufrecht, in Beamer-Größe, als PNG. Das Neuschreiben
    /// entfernt auch die Aufnahmedaten eines Handyfotos (Ort, Gerät).
    /// </summary>
    internal static class Einreichungsbild
    {
        /// <summary>Darüber wird nicht dekodiert: eine kleine Datei kann ausgepackt viele Gigabyte brauchen.</summary>
        internal const long MaxBildpunkte = 60_000_000;

        internal const int MaxKante = 1920;

        /// <summary><c>null</c>, wenn der Inhalt kein lesbares Bild oder zu groß ist.</summary>
        internal static byte[]? Aufbereiten(byte[] inhalt)
        {
            using var daten = SKData.CreateCopy(inhalt);
            using var codec = SKCodec.Create(daten);

            if (codec == null || codec.Info.Width <= 0 || codec.Info.Height <= 0
                || (long)codec.Info.Width * codec.Info.Height > MaxBildpunkte)
                return null;

            using var roh = SKBitmap.Decode(codec);
            if (roh == null)
                return null;

            var faktor = Math.Min(1f, MaxKante / (float)Math.Max(roh.Width, roh.Height));
            var breite = Math.Max(1, (int)Math.Round(roh.Width * faktor));
            var hoehe = Math.Max(1, (int)Math.Round(roh.Height * faktor));
            var gedreht = (int)codec.EncodedOrigin >= (int)SKEncodedOrigin.LeftTop;

            using var ziel = new SKBitmap(gedreht ? hoehe : breite, gedreht ? breite : hoehe, SKColorType.Rgba8888, SKAlphaType.Premul);
            using (var canvas = new SKCanvas(ziel))
            using (var bild = SKImage.FromBitmap(roh))
            {
                canvas.Clear(SKColors.Transparent);
                canvas.SetMatrix(Aufrichten(codec.EncodedOrigin, breite, hoehe));
                canvas.DrawImage(bild, new SKRect(0, 0, breite, hoehe), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
            }

            using var fertig = SKImage.FromBitmap(ziel);
            using var png = fertig.Encode(SKEncodedImageFormat.Png, 100);
            return png.ToArray();
        }

        /// <summary>Bildet ein Bild der Größe b × h aus seiner gespeicherten Lage in die aufrechte ab (EXIF 1-8).</summary>
        private static SKMatrix Aufrichten(SKEncodedOrigin lage, float b, float h) => lage switch
        {
            SKEncodedOrigin.TopRight => Matrix(-1, 0, b, 0, 1, 0),
            SKEncodedOrigin.BottomRight => Matrix(-1, 0, b, 0, -1, h),
            SKEncodedOrigin.BottomLeft => Matrix(1, 0, 0, 0, -1, h),
            SKEncodedOrigin.LeftTop => Matrix(0, 1, 0, 1, 0, 0),
            SKEncodedOrigin.RightTop => Matrix(0, -1, h, 1, 0, 0),
            SKEncodedOrigin.RightBottom => Matrix(0, -1, h, -1, 0, b),
            SKEncodedOrigin.LeftBottom => Matrix(0, 1, 0, -1, 0, b),
            _ => SKMatrix.Identity,
        };

        private static SKMatrix Matrix(float xx, float xy, float x0, float yx, float yy, float y0)
            => new(xx, xy, x0, yx, yy, y0, 0, 0, 1);
    }
}
