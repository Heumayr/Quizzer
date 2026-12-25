using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace Quizzer.Base.Zoom
{
    /// <summary>
    /// Der Zoom eines Fensters (M67): vergrößert den Inhalt nach <see cref="Zoomstufe"/>, lässt das Fenster bis zur Arbeitsfläche
    /// mitwachsen und nimmt Strg+Mausrad, Strg+Plus/Minus und Strg+0 an.
    /// </summary>
    internal sealed class Fensterzoom
    {
        /// <summary>Rahmen und Titelleiste: so viel ist der Inhalt kleiner als das Fenster.</summary>
        private const double RahmenBreite = 16;
        private const double RahmenHoehe = 39;

        /// <summary>So weit darf ein größenveränderliches Fenster in der Höhe schrumpfen, bevor es rollt - seine Listen rollen selbst.</summary>
        private const double Hoehenspielraum = 0.7;

        private readonly WindowBase fenster;
        private readonly Size mindest;
        private readonly DispatcherTimer anzeigedauer = new() { Interval = TimeSpan.FromSeconds(1.2) };

        /// <summary>Die Fenstergröße in Originalgröße, NaN je Richtung, die der Inhalt bestimmt. Nur eine Hand am Fensterrand ändert sie.</summary>
        private Size grund;

        /// <summary>Was zuletzt von hier gesetzt wurde - daran erkennt <see cref="GroesseGeaendert"/> die Hand am Fensterrand.</summary>
        private Size gesetzt;

        private Fensterzoom(WindowBase fenster)
        {
            this.fenster = fenster;
            grund = new Size(Angabe(fenster.Width), Angabe(fenster.Height));
            mindest = Mindestgroesse(fenster);

            SetZoomt(fenster, true);
            fenster.SetResourceReference(System.Windows.Controls.Control.TemplateProperty, "Zoomfenster");
            fenster.PreviewMouseWheel += Rad;
            fenster.PreviewKeyDown += Taste;
            fenster.SizeChanged += GroesseGeaendert;
            fenster.Loaded += (_, _) => Einpassen();
            anzeigedauer.Tick += (_, _) => ZeigeStufe(false);

            // Schwach: die Stufe lebt bis zum Programmende, das Fenster nicht.
            PropertyChangedEventManager.AddHandler(Zoomstufe.Aktuell, StufeGewechselt, string.Empty);

            SetzeGroesse();
        }

        /// <summary>
        /// Steht auf allem, was in einem zoombaren Fenster liegt. Erklärungen und Kontextmenüs hängen nicht im Baum des Fensters und
        /// fragen ihr Element danach (<see cref="ErklaerungsskalaConverter"/>).
        /// </summary>
        public static readonly DependencyProperty ZoomtProperty = DependencyProperty.RegisterAttached(
            "Zoomt", typeof(bool), typeof(Fensterzoom),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

        public static bool GetZoomt(DependencyObject element) => (bool)element.GetValue(ZoomtProperty);

        public static void SetZoomt(DependencyObject element, bool wert) => element.SetValue(ZoomtProperty, wert);

        /// <summary>Aufzurufen, sobald das XAML des Fensters gelesen ist; vorher steht seine Größe nicht fest.</summary>
        internal static Fensterzoom? Anschliessen(WindowBase fenster) => fenster.Zoombar ? new Fensterzoom(fenster) : null;

        /// <summary>Die Größe, die sich die Fensterablage merkt - in Originalgröße, damit sie zu jeder Stufe passt.</summary>
        internal Size ZuMerken(Size aktuell) => new(
            double.IsNaN(grund.Width) ? aktuell.Width / Zoomstufe.Aktuell.Faktor : grund.Width,
            double.IsNaN(grund.Height) ? aktuell.Height / Zoomstufe.Aktuell.Faktor : grund.Height);

        /// <summary>Eine gemerkte Größe übernehmen.</summary>
        internal void Uebernimm(double breite, double hoehe)
        {
            grund = new Size(
                double.IsNaN(grund.Width) ? double.NaN : breite,
                double.IsNaN(grund.Height) ? double.NaN : hoehe);
            SetzeGroesse();
        }

        private static double Angabe(double wert) => double.IsFinite(wert) && wert > 0 ? wert : double.NaN;

        private static Size Mindestgroesse(Window fenster)
        {
            var breite = fenster.MinWidth > 0 ? fenster.MinWidth : Angabe(fenster.Width);
            var hoehe = fenster.MinHeight > 0 ? fenster.MinHeight
                : Angabe(fenster.Height) * (fenster.ResizeMode == ResizeMode.NoResize ? 1 : Hoehenspielraum);

            return new Size(Innen(breite, RahmenBreite), Innen(hoehe, RahmenHoehe));

            static double Innen(double aussen, double rahmen) => double.IsNaN(aussen) ? 0 : Math.Max(0, aussen - rahmen);
        }

        private void StufeGewechselt(object? sender, PropertyChangedEventArgs e)
        {
            SetzeGroesse();
            WendeAn();
            Einpassen();

            if (fenster.IsActive)
                ZeigeStufe(true);
        }

        private void SetzeGroesse()
        {
            var platz = Bildschirm.Arbeitsflaeche(fenster).Size;
            var faktor = Zoomstufe.Aktuell.Faktor;

            // Ohne Zoom gilt die Groesse aus dem XAML oder der Ablage ungekappt - wie vor M67.
            double Ziel(double original, double grenze) => faktor > 1 ? Math.Max(original, Math.Min(original * faktor, grenze)) : original;

            gesetzt = new Size(
                double.IsNaN(grund.Width) ? double.NaN : Ziel(grund.Width, platz.Width),
                double.IsNaN(grund.Height) ? double.NaN : Ziel(grund.Height, platz.Height));

            if (!double.IsNaN(gesetzt.Width))
                fenster.Width = gesetzt.Width;
            if (!double.IsNaN(gesetzt.Height))
                fenster.Height = gesetzt.Height;
        }

        /// <summary>Überträgt die Stufe in die Vorlage. Die entsteht erst beim Auslegen, deshalb auch aus <c>OnApplyTemplate</c>.</summary>
        internal void WendeAn()
        {
            if (fenster.Template?.FindName("PART_Zoom", fenster) is not Zoomflaeche flaeche)
                return;

            flaeche.Faktor = Zoomstufe.Aktuell.Faktor;
            flaeche.Mindestgroesse = mindest;

            if (flaeche.Content is FrameworkElement inhalt)
                inhalt.LayoutTransform = Zoomstufe.Aktuell.Skala;

            flaeche.InvalidateMeasure();
        }

        /// <summary>Schiebt ein gewachsenes Fenster zurück auf den Bildschirm.</summary>
        private void Einpassen()
        {
            if (Zoomstufe.Aktuell.Faktor <= 1 || !fenster.IsLoaded || fenster.WindowState != WindowState.Normal)
                return;

            // Der Bildschirm steht erst jetzt fest, davor galt der Hauptbildschirm.
            SetzeGroesse();

            var platz = Bildschirm.Arbeitsflaeche(fenster);
            fenster.Left = Math.Max(platz.Left, Math.Min(fenster.Left, platz.Right - fenster.ActualWidth));
            fenster.Top = Math.Max(platz.Top, Math.Min(fenster.Top, platz.Bottom - fenster.ActualHeight));
        }

        private void GroesseGeaendert(object sender, SizeChangedEventArgs e)
        {
            if (!fenster.IsLoaded || fenster.WindowState != WindowState.Normal)
                return;

            var faktor = Zoomstufe.Aktuell.Faktor;

            if (e.WidthChanged && Math.Abs(e.NewSize.Width - gesetzt.Width) > 1)
                grund.Width = e.NewSize.Width / faktor;
            if (e.HeightChanged && Math.Abs(e.NewSize.Height - gesetzt.Height) > 1)
                grund.Height = e.NewSize.Height / faktor;
        }

        private void Rad(object sender, MouseWheelEventArgs e)
        {
            if (Keyboard.Modifiers != ModifierKeys.Control || e.Delta == 0)
                return;

            if (e.Delta > 0)
                Zoomstufe.Aktuell.Groesser();
            else
                Zoomstufe.Aktuell.Kleiner();

            e.Handled = true;
        }

        private void Taste(object sender, KeyEventArgs e)
        {
            if (Keyboard.Modifiers is not (ModifierKeys.Control or (ModifierKeys.Control | ModifierKeys.Shift)))
                return;

            e.Handled = Bediene(e.Key);
        }

        /// <summary>Ob die Taste (mit Strg) zum Zoom gehört; führt sie dann aus.</summary>
        internal static bool Bediene(Key taste)
        {
            switch (taste)
            {
                case Key.OemPlus or Key.Add:
                    Zoomstufe.Aktuell.Groesser();
                    return true;

                case Key.OemMinus or Key.Subtract:
                    Zoomstufe.Aktuell.Kleiner();
                    return true;

                case Key.D0 or Key.NumPad0:
                    Zoomstufe.Aktuell.Zuruecksetzen();
                    return true;

                default:
                    return false;
            }
        }

        private void ZeigeStufe(bool an)
        {
            anzeigedauer.Stop();

            if (fenster.Template?.FindName("Anzeige", fenster) is FrameworkElement anzeige)
                anzeige.Visibility = an ? Visibility.Visible : Visibility.Collapsed;

            if (an)
                anzeigedauer.Start();
        }
    }
}
