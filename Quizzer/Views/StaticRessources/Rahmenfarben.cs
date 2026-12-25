using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using System.Windows.Media;

namespace Quizzer.Views.StaticRessources
{
    /// <summary>
    /// Die Farben der Markierungen am Beamer, passend zum Design: der Rahmen um die richtige Antwort und Rahmen samt Schild
    /// des Spielers, der als Nächstes wählt. Bis 2026-12-25 standen dort ein festes Grün und ein festes Hellblau (M62).
    /// <para>
    /// Sie hängen am Animationsstil, weil der schon sagt, welche Farben die Effekte eines Designs tragen - so bekommt auch ein
    /// eigenes Design passende Rahmen. <see cref="Waehler"/> trägt die dunkle Schrift „wählt" und muss sich vom Gold der
    /// Kachelränder unterscheiden, <see cref="Richtig"/> vom Rahmenbild der übrigen Antwortfelder.
    /// </para>
    /// </summary>
    public sealed class Rahmenfarben
    {
        private static readonly Rahmenfarben Party = new("#4CD964", "#4FC3F7");
        private static readonly Rahmenfarben DarkFantasy = new("#FFB347", "#FF8C3A");
        private static readonly Rahmenfarben Neon = new("#00F0FF", "#FF5CE1");
        private static readonly Rahmenfarben Elegant = new("#F0D080", "#8FB4E8");
        private static readonly Rahmenfarben ShadowRift = new("#FFB3C4", "#FF4D68");
        private static readonly Rahmenfarben StarCathedral = new("#FFECBE", "#F0705A");

        private Rahmenfarben(string richtig, string waehler)
        {
            Richtig = Pinsel(richtig);
            Waehler = Pinsel(waehler);
        }

        /// <summary>Der Rahmen um die richtige Antwort.</summary>
        public SolidColorBrush Richtig { get; }

        /// <summary>Rahmen und Schild des Spielers, der als Nächstes wählt.</summary>
        public SolidColorBrush Waehler { get; }

        /// <summary>Die Farben des Designs, mit dem gerade gezeichnet wird.</summary>
        public static Rahmenfarben Current => Zu(Bewegung.Schema);

        /// <summary>Eine unbekannte Zahl bekommt den Auslieferungsstand (AP8).</summary>
        public static Rahmenfarben Zu(AnimationScheme schema) => schema switch
        {
            AnimationScheme.Party => Party,
            AnimationScheme.DarkFantasy => DarkFantasy,
            AnimationScheme.Neon => Neon,
            AnimationScheme.Elegant => Elegant,
            AnimationScheme.ShadowRift => ShadowRift,
            AnimationScheme.StarCathedral => StarCathedral,
            _ => Zu(GameTheme.ShippedAnimationScheme),
        };

        private static SolidColorBrush Pinsel(string farbe)
            => Bewegung.Gefroren(new SolidColorBrush((Color)ColorConverter.ConvertFromString(farbe)));
    }
}
