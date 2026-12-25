using Quizzer.DataModels.Enumerations;
using System.Windows.Media.Animation;

namespace Quizzer.Base.Beamer
{
    /// <summary>
    /// Wie der Beamer von einem Schritt zum nächsten kommt, je Animationsstil des Designs: der alte Inhalt geht, der neue kommt.
    /// <see cref="WegGehen"/> und <see cref="WegKommen"/> sind Einheiten der Bühne in Blätterrichtung; zurück läuft es spiegelbildlich.
    /// </summary>
    public sealed record Schrittablauf(
        TimeSpan Gehen, double WegGehen, double GroesseGehen,
        TimeSpan Warten, TimeSpan Kommen, double WegKommen, double GroesseKommen,
        IEasingFunction Kurve, bool Flackert = false)
    {
        /// <summary>Schiebt schwungvoll weiter und federt leicht nach.</summary>
        private static readonly Schrittablauf Party = new(
            Ms(220), 220, 0.96, Ms(90), Ms(460), 320, 0.96,
            Bewegung.Gefroren(new BackEase { Amplitude = 0.3, EasingMode = EasingMode.EaseOut }));

        /// <summary>Der alte Inhalt versinkt im Dunkel, der neue tritt langsam daraus hervor.</summary>
        private static readonly Schrittablauf DarkFantasy = new(
            Ms(340), 0, 0.92, Ms(240), Ms(760), 0, 1.07,
            Bewegung.Gefroren(new QuarticEase { EasingMode = EasingMode.EaseOut }));

        /// <summary>Aus, und der neue schaltet sich ein wie eine Leuchtröhre.</summary>
        private static readonly Schrittablauf Neon = new(
            Ms(100), 0, 1, Ms(80), Ms(320), 0, 0.98,
            Bewegung.Gefroren(new CubicEase { EasingMode = EasingMode.EaseOut }), Flackert: true);

        /// <summary>Blendet ruhig über, fast ohne Weg.</summary>
        private static readonly Schrittablauf Elegant = new(
            Ms(420), 24, 1, Ms(120), Ms(640), 40, 1,
            Bewegung.Gefroren(new SineEase { EasingMode = EasingMode.EaseInOut }));

        /// <summary>Der Ablauf zu einem Stil; eine unbekannte Zahl bekommt Party, wie in <see cref="Bewegungsablauf"/>.</summary>
        public static Schrittablauf Zu(AnimationScheme schema) => schema switch
        {
            AnimationScheme.DarkFantasy => DarkFantasy,
            AnimationScheme.Neon => Neon,
            AnimationScheme.Elegant => Elegant,
            _ => Party,
        };

        private static TimeSpan Ms(double ms) => TimeSpan.FromMilliseconds(ms);
    }
}
