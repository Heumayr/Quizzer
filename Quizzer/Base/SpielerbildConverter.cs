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
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => value is string name && !string.IsNullOrWhiteSpace(name)
                // Frisch: ein neu gewähltes Bild liegt unter demselben Namen (die Spieler-Id).
                ? Bildlader.Lade(Path.Combine(Settings.FilePathQuizzer, name), frisch: true)
                : null;

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
            => Binding.DoNothing;
    }
}
