using Quizzer.Base;
using Quizzer.DataModels;
using Quizzer.DataModels.Questions;
using Quizzer.DataModels.Questions.Schrittbau;
using Quizzer.Views.GameViews.QuestionViews.Typed.Media;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Quizzer.Views.QuestionTypes.Typed
{
    /// <summary>
    /// Anfang und Ende von Ton oder Video an einer Zeile, samt Probehören (M52). Das <c>MediaElement</c> entsteht erst beim ersten
    /// Anhören - die Maske baut diesen Block für jede Zeile auf.
    /// </summary>
    public partial class UcMedienausschnittView : UserControl
    {
        private MediaElement? element;
        private Ausschnittspieler? spieler;
        private string? geladen;

        public UcMedienausschnittView()
        {
            InitializeComponent();
            Unloaded += (_, _) => Raeume();
            DataContextChanged += (_, _) => Raeume();
        }

        /// <summary>Ohne „bis" - beim Lied (M54) ergibt sich das Ende aus den Stufen.</summary>
        public bool NurAnfang
        {
            get => BisFeld.Visibility != Visibility.Visible;
            set => BisText.Visibility = BisFeld.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
        }

        private void Probe_Click(object sender, RoutedEventArgs e)
        {
            if (spieler is { Laeuft: true })
            {
                Halte();
                return;
            }

            if (DataContext is not StepZeile { HatMedium: true } zeile)
                return;

            var pfad = Path.Combine(Settings.ResourceRootFolder, zeile.Schritt.ResourceFileName);

            if (!File.Exists(pfad))
            {
                Stelle.Text = "Die Datei fehlt auf diesem Rechner.";
                return;
            }

            if (geladen != pfad)
                Lade(pfad);

            spieler!.Setze(zeile.Schritt.Ausschnitt);
            spieler.Starte();
            Probe.Content = "Anhalten";
        }

        private void Lade(string pfad)
        {
            Raeume();

            element = new MediaElement { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Manual, MaxHeight = 180 };
            element.SetBinding(MediaElement.VolumeProperty, new Binding(nameof(Lautstaerke.Anteil)) { Source = Lautstaerke.Aktuell, Mode = BindingMode.OneWay });
            spieler = new Ausschnittspieler(new MediaElementLaufwerk(element), Halte);
            spieler.Weiter += stelle => Stelle.Text = Medienausschnitt.Text((int)stelle.TotalSeconds * 1000) is { Length: > 0 } text ? text : "0:00";
            element.MediaOpened += (_, _) => spieler?.Geoeffnet();
            element.MediaEnded += (_, _) => Halte();
            element.MediaFailed += (_, _) =>
            {
                Halte();
                Stelle.Text = "Diese Datei lässt sich nicht abspielen.";
            };
            Bild.Content = element;
            Regler.Visibility = Visibility.Visible;
            element.Source = new Uri(pfad, UriKind.Absolute);
            geladen = pfad;
        }

        private void Halte()
        {
            spieler?.Halte();
            Probe.Content = "Anhören";
        }

        private void Raeume()
        {
            if (element == null)
                return;

            Halte();
            element.Source = null;
            Bild.Content = null;
            Regler.Visibility = Visibility.Collapsed;
            Stelle.Text = string.Empty;
            (element, spieler, geladen) = (null, null, null);
        }
    }
}
