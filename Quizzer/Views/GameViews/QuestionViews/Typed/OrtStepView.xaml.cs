using Quizzer.Base;
using Quizzer.DataModels.Models.QuestionTypes;
using Quizzer.DataModels.Questions;
using Quizzer.Views.GameViews.Fragefenster;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Quizzer.Views.GameViews.QuestionViews.Typed
{
    /// <summary>
    /// „Wo ist das?" am Beamer und bei der Spielleitung (M54). Ziel und Punkte stehen am Beamer erst auf dem Abschluss - wer noch
    /// tippt, soll niemandem folgen können.
    /// </summary>
    public partial class OrtStepView : UserControlStepViewBase
    {
        private Schaetzauswertung? auswertung;

        public OrtStepView()
        {
            InitializeComponent();

            DataContextChanged += (_, _) => { Beobachte(IsLoaded); Zeichne(); };
            SizeChanged += (_, _) => Zeichne();
            Flaeche.SizeChanged += (_, _) => Zeichne();
            Loaded += (_, _) => { Beobachte(true); Zeichne(); };
            Unloaded += (_, _) => Beobachte(false);
        }

        private QuestionStepViewContext? Kontext => DataContext as QuestionStepViewContext;

        /// <summary>Steht der Abschluss schon, wenn die Runde zugeht, kommen die Punkte nach. Abgemeldet, solange die Ansicht nicht da ist.</summary>
        private void Beobachte(bool an)
        {
            if (auswertung != null)
                auswertung.PropertyChanged -= OnAuswertung;

            auswertung = an ? Kontext?.Schaetzung : null;

            if (auswertung != null)
                auswertung.PropertyChanged += OnAuswertung;
        }

        private void OnAuswertung(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Schaetzauswertung.AppreciateOutcome))
                Zeichne();
        }

        private void Zeichne()
        {
            Punkte.Children.Clear();
            Hinweis.Text = string.Empty;

            if (Kontext?.Question is not LocationQuestion frage)
                return;

            var pfad = Ortsbild.Pfad(frage);
            Bild.Source = Bildlader.Lade(pfad);

            if (Bild.Source == null)
            {
                Melde(string.IsNullOrWhiteSpace(frage.ImageFileName) ? "Für diese Frage ist noch kein Bild hinterlegt."
                    : pfad == null ? "Das Bild dieser Frage liegt nicht im Datenordner."
                    : "Das Bild dieser Frage lässt sich nicht anzeigen.");
                return;
            }

            if (!Kontext.ZeigtLoesung || Bildlage() is not { } lage)
                return;

            ZeichneLoesung(frage.Ziel, lage);
        }

        private void ZeichneLoesung(Bildpunkt? ziel, Rect lage)
        {
            var tipps = Kontext?.Schaetzung?.Ortstipps ?? [];
            var belegt = new List<Rect>();

            if (ziel is { } mitte)
            {
                foreach (var sieger in tipps.Where(t => t.IstSieger))
                    Punkte.Children.Add(Verbindung(Auf(sieger.Punkt, lage), Auf(mitte, lage)));

                Setze(Auf(mitte, lage), "Ziel", Brushes.LimeGreen, 40, lage, belegt);
            }

            // Der Sieger zuerst: sein Name bekommt den besten Platz.
            foreach (var tipp in tipps.OrderByDescending(t => t.IstSieger))
                Setze(Auf(tipp.Punkt, lage), tipp.IstSieger ? $"★ {tipp.Name}" : tipp.Name, tipp.IstSieger ? Brushes.Gold : Brushes.WhiteSmoke, 26, lage, belegt);

            if (Kontext is { IsMasterView: true })
                Melde(Kontext.Schaetzung?.AppreciateSummary ?? string.Empty);
        }

        private void Setze(Point punkt, string name, Brush farbe, double durchmesser, Rect lage, List<Rect> belegt)
        {
            var rand = new Ellipse { Width = durchmesser + 8, Height = durchmesser + 8, Stroke = Brushes.Black, StrokeThickness = 8 };
            var ring = new Ellipse { Width = durchmesser + 4, Height = durchmesser + 4, Stroke = farbe, StrokeThickness = 5 };
            var kern = new Ellipse { Width = 8, Height = 8, Fill = farbe, Stroke = Brushes.Black, StrokeThickness = 1 };

            foreach (var form in new[] { rand, ring, kern })
                Lege(form, punkt.X - form.Width / 2, punkt.Y - form.Height / 2);

            var schild = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0xD9, 0x10, 0x10, 0x10)),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 2, 10, 4),
                Child = new TextBlock { Text = name, Foreground = farbe, FontSize = 28, FontWeight = FontWeights.Bold, MaxWidth = 320, TextTrimming = TextTrimming.CharacterEllipsis },
            };
            schild.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

            var platz = Punktbeschriftung.Platziere(punkt, schild.DesiredSize, lage, belegt);
            belegt.Add(platz);
            Lege(schild, platz.X, platz.Y);
        }

        private void Lege(UIElement element, double x, double y)
        {
            Canvas.SetLeft(element, x);
            Canvas.SetTop(element, y);
            Punkte.Children.Add(element);
        }

        private static Line Verbindung(Point von, Point nach) => new()
        {
            X1 = von.X,
            Y1 = von.Y,
            X2 = nach.X,
            Y2 = nach.Y,
            Stroke = Brushes.Gold,
            StrokeThickness = 4,
            StrokeDashArray = [3, 2],
        };

        private static Point Auf(Bildpunkt punkt, Rect lage) => new(lage.X + punkt.X * lage.Width, lage.Y + punkt.Y * lage.Height);

        /// <summary>Nur für die Spielleitung - am Beamer soll niemand über ein fehlendes Bild rätseln.</summary>
        private void Melde(string text) => Hinweis.Text = IsMasterView || Kontext?.IsMasterView == true ? text : string.Empty;

        /// <summary>Wo das Bild wirklich liegt - <c>Stretch=Uniform</c> lässt an zwei Seiten Rand.</summary>
        private Rect? Bildlage()
        {
            if (Bild.Source is not BitmapSource quelle || Flaeche.ActualWidth <= 0 || Flaeche.ActualHeight <= 0)
                return null;

            var faktor = Math.Min(Flaeche.ActualWidth / quelle.PixelWidth, Flaeche.ActualHeight / quelle.PixelHeight);
            var (breite, hoehe) = (quelle.PixelWidth * faktor, quelle.PixelHeight * faktor);

            return new Rect((Flaeche.ActualWidth - breite) / 2, (Flaeche.ActualHeight - hoehe) / 2, breite, hoehe);
        }
    }
}
