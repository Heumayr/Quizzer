using System.Globalization;

namespace Quizzer.DataModels.Questions
{
    /// <summary>Eine Stelle in einem Bild, je 0 bis 1 (M54) - so schickt sie auch das Telefon: <c>0.4210;0.7300</c>.</summary>
    public readonly record struct Bildpunkt(double X, double Y)
    {
        /// <summary>Die Eingabeart am Telefon - <c>inputType</c> in <c>inputLayout.js</c>.</summary>
        public const string InputType = "pin";

        /// <summary>Kommt aus dem WLAN: alles außerhalb des Bildes und jede andere Form wird verworfen.</summary>
        public static Bildpunkt? Lies(string? text)
        {
            var teile = (text ?? string.Empty).Split(';');

            return teile.Length == 2 && LiesAnteil(teile[0]) is { } x && LiesAnteil(teile[1]) is { } y ? new Bildpunkt(x, y) : null;
        }

        private static double? LiesAnteil(string text)
            => double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var wert) && wert is >= 0 and <= 1
                ? wert
                : null;

        public string AlsText() => string.Create(CultureInfo.InvariantCulture, $"{X:0.0000};{Y:0.0000}");

        /// <summary>Der Abstand in Anteilen der Bildbreite; ohne das Seitenverhältnis zählte bei einem breiten Bild die Höhe zu viel.</summary>
        /// <param name="ziel">Die andere Stelle.</param>
        /// <param name="breiteZuHoehe">Breite durch Höhe des Bildes.</param>
        public double AbstandZu(Bildpunkt ziel, double breiteZuHoehe)
        {
            var hoehe = (Y - ziel.Y) / (double.IsFinite(breiteZuHoehe) && breiteZuHoehe > 0 ? breiteZuHoehe : 1);

            return Math.Sqrt(((X - ziel.X) * (X - ziel.X)) + (hoehe * hoehe));
        }
    }
}
