using Quizzer.Base;
using Quizzer.DataModels.Questions;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Input;

namespace Quizzer.Views.HelperViewModels
{
    /// <summary>Öffnet einen Link aus den Notizen im Browser dieses Rechners.</summary>
    public static class Quellenoeffner
    {
        /// <summary>Tests setzen hier etwas ein, das keinen Browser startet.</summary>
        internal static Action<Uri> Starte { get; set; } = StarteBrowser;

        public static ICommand Command { get; } = new RelayCommand(link =>
        {
            if (link is not Quellenlink { Adresse: var adresse } || adresse.Scheme != Uri.UriSchemeHttps && adresse.Scheme != Uri.UriSchemeHttp)
                return;

            try
            {
                Starte(adresse);
            }
            catch (Exception e) when (e is Win32Exception or InvalidOperationException)
            {
                UserPrompt.Inform($"Der Browser ließ sich nicht öffnen: {e.Message}\n\n{adresse.AbsoluteUri}", "Quelle öffnen");
            }
        });

        internal static void StarteBrowser(Uri adresse)
        {
            using var _ = Process.Start(new ProcessStartInfo(adresse.AbsoluteUri) { UseShellExecute = true });
        }
    }

    /// <summary>Notizen hinein, ihre Links heraus.</summary>
    public sealed class QuellenConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => Quellenlinks.Lies(value as string);

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    /// <summary>Wohin der Knopf führt - ausgeschrieben, denn der Link kann aus einem KI-Entwurf stammen.</summary>
    public sealed class QuellenhinweisConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            => value is Quellenlink link ? $"Öffnet im Browser dieses Rechners, die Spieler sehen es nicht:\n{link.Adresse}" : string.Empty;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}
