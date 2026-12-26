using QRCoder;
using System.Globalization;
using System.Text;

namespace Quizzer.Server.Web
{
    /// <summary>
    /// Ein QR-Code als eingebettetes SVG (M73). Kein Bild von einer Adresse: die CSP der Seiten laedt keine Bilder, und
    /// der Inhalt - der Schluessel der Zwei-Faktor-Anmeldung - soll in keinem Zwischenspeicher liegen.
    /// </summary>
    internal static class QrBild
    {
        /// <param name="inhalt">Was der Code traegt; steht nur als Punktmuster im Ergebnis.</param>
        /// <param name="beschriftung">Klartext fuer Vorleseprogramme, wird hier maskiert.</param>
        public static string Svg(string inhalt, string beschriftung)
        {
            using var generator = new QRCodeGenerator();
            using var data = generator.CreateQrCode(inhalt, QRCodeGenerator.ECCLevel.M);

            // Die Matrix bringt ihren hellen Rand schon mit.
            var seite = data.ModuleMatrix.Count;
            var punkte = new StringBuilder();

            for (var y = 0; y < seite; y++)
            {
                for (var x = 0; x < seite; x++)
                {
                    if (data.ModuleMatrix[y][x])
                        punkte.Append(CultureInfo.InvariantCulture, $"M{x} {y}h1v1h-1z");
                }
            }

            return $"""
                <svg class="qr" role="img" aria-label="{WebSeite.Text(beschriftung)}" viewBox="0 0 {seite} {seite}" shape-rendering="crispEdges" xmlns="http://www.w3.org/2000/svg"><rect width="{seite}" height="{seite}" fill="#fff"/><path d="{punkte}" fill="#000"/></svg>
                """;
        }
    }
}
