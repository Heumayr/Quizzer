using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Quizzer.Views
{
    /// <summary>
    /// Die Vorschau eines Animationsstils im Design-Fenster: der Auftritt des Siegers mit seinem Licht -
    /// mit
    /// demselben Code wie am Beamer. Spielt bei jeder neuen Auswahl von selbst. Der Stil des laufenden Programms
    /// (<see cref="Bewegung.Schema"/>) bleibt dabei, wie er ist.
    /// </summary>
    public partial class UcAnimationPreview : UserControl
    {
        public static readonly DependencyProperty SchemaProperty = DependencyProperty.Register(
            nameof(Schema), typeof(AnimationScheme), typeof(UcAnimationPreview),
            new PropertyMetadata(GameTheme.ShippedAnimationScheme, (d, _) => ((UcAnimationPreview)d).Zeige()));

        public AnimationScheme Schema
        {
            get => (AnimationScheme)GetValue(SchemaProperty);
            set => SetValue(SchemaProperty, value);
        }

        public UcAnimationPreview()
        {
            InitializeComponent();
            Loaded += (_, _) => Zeige();
        }

        private void Vorspielen_Click(object sender, RoutedEventArgs e) => Zeige();

        private void Zeige()
        {
            var (grund, rand, schrift) = Farben(Schema);

            Karte.Background = Pinsel(grund);
            Karte.BorderBrush = Pinsel(rand);
            Schrift.Foreground = Pinsel(schrift);
            Abgeschaltet.Visibility = Bewegung.Aktiv ? Visibility.Collapsed : Visibility.Visible;

            if (!IsLoaded)
                return;

            Bewegung.Auftritt(Karte, BewegungsStil.Kroenen, schema: Schema);
            Licht.Spiele(Schema);
        }

        /// <summary>Grund, Rand und Schrift der Probekarte je Stil; eine unbekannte Zahl zeigt den Auslieferungsstand (AP8).</summary>
        internal static (string Grund, string Rand, string Schrift) Farben(AnimationScheme schema) => schema switch
        {
            AnimationScheme.Party => ("#1F6FEB", "#8AB8FF", "#FFFFFF"),
            AnimationScheme.DarkFantasy => ("#3B1409", "#FF8C3A", "#FFE2BD"),
            AnimationScheme.Neon => ("#070A18", "#00F0FF", "#E6FDFF"),
            AnimationScheme.Elegant => ("#131A2C", "#C9A24B", "#F3DCA6"),
            AnimationScheme.ShadowRift => ("#1C1822", "#FF2A4A", "#FFD9E4"),
            AnimationScheme.StarCathedral => ("#4A0E14", "#DEA448", "#FFECC0"),
            _ => Farben(GameTheme.ShippedAnimationScheme),
        };

        private static SolidColorBrush Pinsel(string farbe) => new((Color)ColorConverter.ConvertFromString(farbe));
    }
}
