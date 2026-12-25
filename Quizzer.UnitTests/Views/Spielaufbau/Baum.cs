using System.Windows;
using System.Windows.Media;

namespace Quizzer.UnitTests.Views.Spielaufbau
{
    /// <summary>Alle Elemente eines Typs im Sichtbaum.</summary>
    internal static class Baum
    {
        public static IEnumerable<T> Alle<T>(DependencyObject wurzel) where T : DependencyObject
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(wurzel); i++)
            {
                var kind = VisualTreeHelper.GetChild(wurzel, i);

                if (kind is T treffer)
                    yield return treffer;

                foreach (var tiefer in Alle<T>(kind))
                    yield return tiefer;
            }
        }
    }
}
