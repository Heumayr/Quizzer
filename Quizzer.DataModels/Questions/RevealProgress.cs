using Quizzer.DataModels.Enumerations;

namespace Quizzer.DataModels.Questions
{
    /// <summary>Der sichtbare Teil des Bildes, als Anteile des Bildes.</summary>
    public readonly record struct RevealViewport(double X, double Y, double Size);

    /// <summary>
    /// Wie weit eine Aufdeckfrage ist: der Anteil der Verschleierung je Schritt und was daraus bei Ausschnitt und Lichtkegel wird.
    /// Gerechnet wird nur hier - Editor, Fragefenster und Beamer zeigen dasselbe Bild in drei Größen.
    /// </summary>
    public static class RevealProgress
    {
        /// <summary>
        /// Wie viel noch verschleiert ist: 1 am Anfang, 0 ist das klare Bild. Ohne Aufdeckschritte und auf der Auflösung immer 0 -
        /// ein Bild, das nie klar wird, wäre eine Frage, die niemand beantworten kann.
        /// </summary>
        /// <param name="options">Verlauf, Rest und eigene Werte.</param>
        /// <param name="steps">Wie viele Aufdeckschritte es gibt.</param>
        /// <param name="shown">Wie viele gezeigt sind; dazwischen liegende Werte gehen fließend über.</param>
        /// <param name="finished">Ob die Auflösung steht.</param>
        public static double Share(RevealOptions options, int steps, double shown, bool finished)
        {
            ArgumentNullException.ThrowIfNull(options);

            if (steps <= 0 || finished)
                return 0;

            shown = Math.Clamp(shown, 0, steps);

            var ganze = (int)Math.Floor(shown);
            var stufe = Stage(options, steps, ganze);

            return ganze >= steps ? stufe : stufe + (Stage(options, steps, ganze + 1) - stufe) * (shown - ganze);
        }

        /// <summary>Die Werte aller Schritte - für die Liste im Editor und als Ausgangspunkt der eigenen Werte.</summary>
        public static IReadOnlyList<double> Stages(RevealOptions options, int steps)
            => [.. Enumerable.Range(1, Math.Max(steps, 0)).Select(i => Stage(options, steps, i))];

        private static double Stage(RevealOptions options, int steps, int step)
        {
            if (step <= 0)
                return 1;

            if (options.Curve == RevealCurve.Custom)
                return options.Stages is { } werte && step <= werte.Count ? werte[step - 1] : 0;

            var offen = !options.StartAtFull ? (double)(steps - step) / steps
                : steps == 1 ? 1
                : (double)(steps - step) / (steps - 1);

            var anteil = options.Curve switch
            {
                RevealCurve.SlowStart => 1 - (1 - offen) * (1 - offen),
                RevealCurve.FastStart => offen * offen,
                _ => offen,
            };

            return options.Remainder + (1 - options.Remainder) * anteil;
        }

        /// <summary>
        /// Der Ausschnitt zu einem Anteil. Vergrößert wird geometrisch, damit jeder Schritt gleich viel weiter wirkt; am Rand rückt
        /// der Blick nach innen, statt neben das Bild zu zeigen.
        /// </summary>
        public static RevealViewport Viewport(double zoomFactor, double share, double focusX, double focusY)
        {
            var groesse = 1 / Math.Pow(Math.Max(zoomFactor, 1), Math.Clamp(share, 0, 1));

            return new(
                Math.Clamp(focusX - groesse / 2, 0, 1 - groesse),
                Math.Clamp(focusY - groesse / 2, 0, 1 - groesse),
                groesse);
        }

        /// <summary>Der Radius des Lichtkegels als Anteil der Bildbreite; <c>null</c>, wenn das ganze Bild frei ist.</summary>
        /// <param name="heightToWidth">Höhe durch Breite des Bildes.</param>
        public static double? LightRadius(double start, double share, double focusX, double focusY, double heightToWidth)
        {
            if (share <= 0)
                return null;

            var dx = Math.Max(focusX, 1 - focusX);
            var dy = Math.Max(focusY, 1 - focusY) * heightToWidth;
            var ganz = Math.Max(Math.Sqrt(dx * dx + dy * dy), start);

            return start + (ganz - start) * (1 - Math.Min(share, 1));
        }
    }
}
