using Quizzer.DataModels;
using System.Globalization;
using System.IO;
using System.Windows.Data;

namespace Quizzer.Base
{
    /// <summary>
    /// Vom Bilddateinamen eines Mitspielers (relativ zum Datenordner) zum Bild - oder nichts, wenn keins
    /// hinterlegt oder lesbar ist (M43). Über den <see cref="Bildlader"/>: eine kaputte Datei bricht die
    /// Liste nicht, sie bleibt nur ohne Bild.
    /// </summary>
    public sealed class SpielerbildConverter : IValueConverter
    {
        /// <summary>Für die Spielansichten - dort steht der Konverter in keiner Ressourcenliste.</summary>
        public static readonly SpielerbildConverter Instance = new();

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => value is string name && !string.IsNullOrWhiteSpace(name)
                // Ein neu gewähltes Bild liegt unter demselben Namen (die Spieler-Id). Ein voller Pfad bleibt, wie er ist.
                ? Bildlader.LadeAktuell(Path.Combine(Settings.FilePathQuizzer, name))
                : null;

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => Binding.DoNothing;
    }
}
