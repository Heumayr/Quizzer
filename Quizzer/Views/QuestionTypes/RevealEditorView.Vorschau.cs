using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Questions;
using Quizzer.Views.GameViews.QuestionViews.Typed;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Quizzer.Views.QuestionTypes
{
    /// <summary>
    /// Die Vorschau unter dem Bild: jeder Schritt, wie ihn der Beamer zeigt (M78). Gezeichnet mit <see cref="Aufdeckbild"/>, also mit
    /// demselben Element wie am Abend.
    /// </summary>
    public partial class RevealEditorView
    {
        /// <summary>Unschärfe und Raster haben nichts einzuzeichnen - dort steht immer die Vorschau.</summary>
        private bool Vorschau => art is RevealMode.Blur or RevealMode.Pixelate || WieAmBeamer.IsChecked == true;

        private Bildlage? Bildlage() => Bild.Lage;

        private int Vorschauschritt => (int)VorschauSchieber.Value;

        private void Vorschau_Changed(object sender, RoutedEventArgs e) => Zeichne();

        private void VorschauSchritt_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (IsLoaded)
                Zeichne();
        }

        /// <summary>Der Zustand auf einem Schritt, 1 bis zur Schrittzahl; einer mehr ist die Auflösung.</summary>
        private Aufdeckzustand ZustandAuf(int schritt)
        {
            var optionen = einstellungen.Optionen;
            var schritte = GewuenschteSchritte;
            var ganz = schritt > schritte;
            var normal = RevealAreas.Normalisiert(flaechen);

            return new()
            {
                Mode = art,
                Staerke = einstellungen.Staerke,
                Optionen = optionen,
                Anteil = RevealProgress.Share(optionen, schritte, schritt, ganz),
                Verdeckt = ganz ? [] : [.. normal.Select((f, i) => (i, f)).Where(f => (f.f.Step ?? 0) >= schritt)],
                FokusX = optionen.FocusX,
                FokusY = optionen.FocusY,
                Aufgeloest = ganz,
            };
        }

        private void ZeigeVorschau()
        {
            var schritte = GewuenschteSchritte;

            WieAmBeamer.Visibility = art is RevealMode.Blur or RevealMode.Pixelate ? Visibility.Collapsed : Visibility.Visible;
            VorschauSchieber.Maximum = schritte + 1;
            VorschauSchieber.IsEnabled = Vorschau && schritte > 0;

            // Beim Einrichten liegt das ganze Bild da; die Flächen und Rahmen kommen darüber.
            Bild.Zeige(ZustandAuf(Vorschau ? Vorschauschritt : schritte + 1));

            VorschauText.Text = !Vorschau ? "Einschalten, um die Schritte durchzusehen."
                : Vorschauschritt > schritte ? "Auflösung: das ganze Bild"
                : $"Schritt {Vorschauschritt} von {schritte}: {Schrittname(Vorschauschritt)}";
        }

        /// <summary>Was ein Schritt zeigt, in Worten.</summary>
        private string Schrittname(int schritt)
        {
            var zustand = ZustandAuf(schritt);

            if (art == RevealMode.Areas)
                return zustand.Verdeckt.Count == 0 ? "alles frei" : $"noch {zustand.Verdeckt.Count} Fläche(n)";

            return zustand.Anteil <= 0 ? "ganzes Bild klar" : RevealStepView.Beschreibung(zustand);
        }

        private void SetzeStelle(Point punkt)
        {
            if (Bild.StelleBei(punkt) is { } stelle)
                einstellungen.Stelle = stelle;
        }

        /// <summary>Zeichnet je Schritt ein, was von Ausschnitt oder Lichtkegel frei ist - mit der Schrittnummer am oberen Rand.</summary>
        private void ZeichneStelle()
        {
            if (Bildlage() is not { } lage)
                return;

            var optionen = einstellungen.Optionen;
            var letzter = -1.0;

            for (var schritt = 1; schritt <= GewuenschteSchritte; schritt++)
            {
                var anteil = RevealProgress.Share(optionen, GewuenschteSchritte, schritt, false);

                // Gleiche Rahmen übereinander gäben nur einen Zahlensalat.
                if (anteil <= 0 || Math.Abs(anteil - letzter) < 0.001)
                    continue;

                letzter = anteil;

                Rect rahmen;
                Shape form;

                if (art == RevealMode.Zoom)
                {
                    var blick = RevealProgress.Viewport(optionen.ZoomFactor, anteil, optionen.FocusX, optionen.FocusY);
                    rahmen = new(lage.Links + blick.X * lage.Breite, lage.Oben + blick.Y * lage.Hoehe, blick.Size * lage.Breite, blick.Size * lage.Hoehe);
                    form = new Rectangle();
                }
                else
                {
                    var radius = lage.Breite * RevealProgress.LightRadius(
                        optionen.LightRadius, anteil, optionen.FocusX, optionen.FocusY, lage.Hoehe / lage.Breite)!.Value;
                    rahmen = new(lage.Links + optionen.FocusX * lage.Breite - radius, lage.Oben + optionen.FocusY * lage.Hoehe - radius, 2 * radius, 2 * radius);
                    form = new Ellipse();
                }

                form.Width = rahmen.Width;
                form.Height = rahmen.Height;
                form.Stroke = schritt == 1 ? Brushes.Orange : Brushes.Wheat;
                form.StrokeThickness = schritt == 1 ? 3 : 1.5;
                Canvas.SetLeft(form, rahmen.Left);
                Canvas.SetTop(form, rahmen.Top);
                Ueberdeckungen.Children.Add(form);

                var nummer = new TextBlock
                {
                    Text = schritt.ToString(),
                    Foreground = Brushes.Wheat,
                    Background = new SolidColorBrush(Color.FromArgb(180, 0, 0, 0)),
                    Padding = new Thickness(5, 0, 5, 1),
                    FontWeight = FontWeights.Bold,
                };

                Canvas.SetLeft(nummer, rahmen.Left + rahmen.Width / 2 - 8);
                Canvas.SetTop(nummer, Math.Max(rahmen.Top, lage.Oben));
                Ueberdeckungen.Children.Add(nummer);
            }
        }
    }
}
