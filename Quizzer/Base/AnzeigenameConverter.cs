using Quizzer.Extentions;
using System.Globalization;
using System.Windows.Data;

namespace Quizzer.Base
{
    /// <summary>Der deutsche Name eines Aufzählungswerts aus seiner <c>[Description]</c>, etwa „Stufe 3" statt „Level3" (M75, FP9).</summary>
    public sealed class AnzeigenameConverter : IValueConverter
    {
        public static readonly AnzeigenameConverter Instance = new();

        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value.DescriptionOrString();

        public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
    }
}
