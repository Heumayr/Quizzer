using System.Windows;

namespace Quizzer.Views.GameViews.QuestionViews.Typed
{
    /// <summary>
    /// Wohin der Name neben einem Punkt kommt (M54): die erste Seite, auf der er im Bild bleibt und keinen früheren Namen
    /// verdeckt. Liegen alle dicht beisammen, rückt er darunter weiter.
    /// </summary>
    internal static class Punktbeschriftung
    {
        private const double Abstand = 22;
        private const int MaxVersuche = 12;

        internal static Rect Platziere(Point punkt, Size groesse, Rect rahmen, IReadOnlyCollection<Rect> belegt)
        {
            Rect[] seiten =
            [
                new(new Point(punkt.X + Abstand, punkt.Y - groesse.Height / 2), groesse),
                new(new Point(punkt.X - Abstand - groesse.Width, punkt.Y - groesse.Height / 2), groesse),
                new(new Point(punkt.X - groesse.Width / 2, punkt.Y + Abstand), groesse),
                new(new Point(punkt.X - groesse.Width / 2, punkt.Y - Abstand - groesse.Height), groesse),
            ];

            foreach (var seite in seiten)
            {
                if (rahmen.Contains(seite) && !belegt.Any(seite.IntersectsWith))
                    return seite;
            }

            var platz = InDenRahmen(seiten[0], rahmen);

            for (var i = 0; i < MaxVersuche && belegt.Any(platz.IntersectsWith); i++)
            {
                var hindernis = belegt.First(platz.IntersectsWith);
                platz = new Rect(new Point(platz.X, hindernis.Bottom + 1), groesse);
            }

            // Unten aus dem Bild gerückt: lieber überdecken als abschneiden.
            return InDenRahmen(platz, rahmen);
        }

        private static Rect InDenRahmen(Rect r, Rect rahmen)
            => new(Math.Clamp(r.X, rahmen.Left, Math.Max(rahmen.Left, rahmen.Right - r.Width)),
                   Math.Clamp(r.Y, rahmen.Top, Math.Max(rahmen.Top, rahmen.Bottom - r.Height)), r.Width, r.Height);
    }
}
