using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace Quizzer.Base.Zoom
{
    /// <summary>
    /// Die Vergrößerung einer Erklärung oder eines Kontextmenüs: die des Programms, wenn das Element (erster Wert) in einem
    /// zoombaren Fenster liegt. Der zweite Wert ist die Stufe - nur damit die Bindung bei einem Wechsel neu rechnet.
    /// </summary>
    public sealed class ErklaerungsskalaConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
            => values[0] is DependencyObject element && Fensterzoom.GetZoomt(element) ? Zoomstufe.Aktuell.Skala : Transform.Identity;

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }
}
