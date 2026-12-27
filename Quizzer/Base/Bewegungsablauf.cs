using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using System.Windows.Media.Animation;

namespace Quizzer.Base
{
    /// <summary>
    /// Was ein Animationsstil an den Auftritten von <see cref="Bewegung"/> ändert: Dauer, Anfangsgröße und Kurve. Welches
    /// Element wie auftritt, sagt weiter die Ansicht (<see cref="BewegungsStil"/>).
    /// <para>
    /// <b>Nie größer als 1,12 beginnen:</b> die Einblendungen am Beamer haben nur 24 Punkte Rand und würden sonst angeschnitten.
    /// </para>
    /// </summary>
    public sealed record Bewegungsablauf(
        TimeSpan Dauer, TimeSpan SprungDauer, double GleitenVon, double ZoomVon, double SprungVon,
        TimeSpan KroenungDauer, double KroenungVon,
        IEasingFunction Kurve, IEasingFunction SprungKurve, bool Flackert = false)
    {
        /// <summary>Wie lange eine Kachel an ihren neuen Platz wandert: länger als ein Auftritt, das Auge muss ihr folgen können.</summary>
        public TimeSpan WanderDauer => SprungDauer + Ms(400);

        private static readonly IEasingFunction Auslaufend = Bewegung.Gefroren(new CubicEase { EasingMode = EasingMode.EaseOut });
        private static readonly IEasingFunction Schwer = Bewegung.Gefroren(new QuarticEase { EasingMode = EasingMode.EaseOut });
        private static readonly IEasingFunction Sanft = Bewegung.Gefroren(new SineEase { EasingMode = EasingMode.EaseInOut });

        /// <summary>Springt über die volle Größe hinaus und zurück; der Sprung dauert länger, sonst sieht man das nicht.</summary>
        private static readonly Bewegungsablauf Party = new(Ms(260), Ms(480), 36, 0.88, 0.55, Ms(750), 0.3,
            Auslaufend, Bewegung.Gefroren(new BackEase { Amplitude = 0.45, EasingMode = EasingMode.EaseOut }));

        /// <summary>Tritt aus dem Schatten: etwas zu groß und dunkel, senkt sich langsam und schwer an seinen Platz.</summary>
        private static readonly Bewegungsablauf DarkFantasy = new(Ms(520), Ms(780), 60, 1.06, 1.12, Ms(1500), 1.12, Schwer, Schwer);

        /// <summary>Schaltet sich ein wie eine Leuchtröhre.</summary>
        private static readonly Bewegungsablauf Neon = new(Ms(200), Ms(300), 14, 0.97, 0.94, Ms(500), 0.92, Auslaufend, Auslaufend, Flackert: true);

        /// <summary>Blendet ruhig ein, fast ohne Weg.</summary>
        private static readonly Bewegungsablauf Elegant = new(Ms(600), Ms(800), 12, 0.98, 0.96, Ms(1600), 0.95, Sanft, Sanft);

        /// <summary>Bricht hervor: klein aus der Tiefe, schnell da, ein kurzer Ruck über das Ziel hinaus.</summary>
        private static readonly Bewegungsablauf Schattenriss = new(Ms(380), Ms(560), 84, 0.8, 0.5, Ms(1000), 0.4,
            Auslaufend, Bewegung.Gefroren(new BackEase { Amplitude = 0.22, EasingMode = EasingMode.EaseOut }));

        /// <summary>Setzt sich wie ein Siegel: etwas zu groß, wird erst langsam und dann schwer an seinen Platz gedrückt.</summary>
        private static readonly Bewegungsablauf Sternenkathedrale = new(Ms(560), Ms(700), -48, 1.04, 1.12, Ms(1300), 1.12,
            Schwer, Bewegung.Gefroren(new CubicEase { EasingMode = EasingMode.EaseInOut }));

        /// <summary>
        /// Der Ablauf zu einem Stil; eine unbekannte Zahl bekommt den Auslieferungsstand, wie überall
        /// (<see cref="GameTheme.KnownOrShipped"/>) - bis 2026-12-25 stand hier Party, entgegen diesem Satz (AP8).
        /// </summary>
        public static Bewegungsablauf Zu(AnimationScheme schema) => schema switch
        {
            AnimationScheme.Party => Party,
            AnimationScheme.DarkFantasy => DarkFantasy,
            AnimationScheme.Neon => Neon,
            AnimationScheme.Elegant => Elegant,
            AnimationScheme.ShadowRift => Schattenriss,
            AnimationScheme.StarCathedral => Sternenkathedrale,
            _ => Zu(GameTheme.ShippedAnimationScheme),
        };

        private static TimeSpan Ms(double ms) => TimeSpan.FromMilliseconds(ms);
    }
}
