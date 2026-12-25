using System.Globalization;

namespace Quizzer.DataModels.Questions
{
    /// <summary>
    /// Welcher Teil von Ton oder Video gespielt wird (M52), in Millisekunden. 0 heißt: vom Anfang, bis zum Schluss.
    /// </summary>
    public readonly record struct Medienausschnitt(int StartMs, int EndMs)
    {
        /// <summary>Weiter als ein Tag reicht keine Datei - die Grenze hält unsinnige Werte aus Bündel und Abgleich fern.</summary>
        public const int MaxMs = 24 * 60 * 60 * 1000;

        public static Medienausschnitt Ganz => default;

        public TimeSpan Start => TimeSpan.FromMilliseconds(StartMs);

        /// <summary>Wo Schluss ist; <c>null</c> am Ende der Datei - auch wenn das Ende nicht hinter dem Anfang liegt.</summary>
        public TimeSpan? Ende => EndMs > StartMs ? TimeSpan.FromMilliseconds(EndMs) : null;

        /// <summary>Ob das Ende gesetzt ist, aber nicht hinter dem Anfang liegt.</summary>
        public bool IstVerdreht => EndMs > 0 && EndMs <= StartMs;

        /// <summary>Die Beanstandung eines Werts, oder <c>null</c> - für Bündel und Abgleich.</summary>
        public static string? Problem(double ms)
            => ms is < 0 or > MaxMs ? $"Anfang oder Ende eines Mediums liegt außerhalb der Datei ({ms} ms)." : null;

        /// <summary>Die Zeit, wie man sie eintippt: „1:23" oder „1:23,5"; leer bei 0.</summary>
        public static string Text(int ms)
        {
            if (ms <= 0)
                return string.Empty;

            var zeit = TimeSpan.FromMilliseconds(ms);
            var bruch = ms % 1000 == 0 ? string.Empty : "," + (ms % 1000).ToString("000", CultureInfo.InvariantCulture).TrimEnd('0');

            return zeit.TotalHours >= 1
                ? $"{(int)zeit.TotalHours}:{zeit.Minutes:00}:{zeit.Seconds:00}{bruch}"
                : $"{zeit.Minutes}:{zeit.Seconds:00}{bruch}";
        }

        /// <summary>Liest „83", „1:23", „1:23,5" oder „1:02:03"; leer heißt 0. <c>false</c>, wenn es keine Zeit ist.</summary>
        public static bool TryLies(string? text, out int ms)
        {
            ms = 0;

            if (string.IsNullOrWhiteSpace(text))
                return true;

            var teile = text.Trim().Replace(',', '.').Split(':');
            double sekunden = 0;

            if (teile.Length > 3)
                return false;

            for (var i = 0; i < teile.Length; i++)
            {
                // Nur die Sekunden dürfen Nachkommastellen haben; hinter einem Doppelpunkt geht es bis 59.
                var stil = i == teile.Length - 1 ? NumberStyles.AllowDecimalPoint : NumberStyles.None;

                if (!double.TryParse(teile[i], stil, CultureInfo.InvariantCulture, out var wert) || (i > 0 && wert >= 60))
                    return false;

                sekunden = (sekunden * 60) + wert;
            }

            if (sekunden * 1000 > MaxMs)
                return false;

            ms = (int)Math.Round(sekunden * 1000);
            return true;
        }
    }
}
