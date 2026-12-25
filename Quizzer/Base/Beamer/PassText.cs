using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Quizzer.Base.Beamer
{
    /// <summary>
    /// Text, der seine Schriftgröße der Fläche anpasst: so groß wie <see cref="MaxSchrift"/>, sonst die größte, bei der alles
    /// hineinpasst. Er bricht an der wirklichen Breite um, und kein Wort wird zerteilt.
    /// <para>
    /// <b>Ersetzt <c>Viewbox</c> um einen <c>TextBlock</c>:</b> dort wurde kurzer Text riesig und ein langer Satz zu einer
    /// winzigen Zeile, weil die Viewbox die gerechnete Zeile streckt statt die Schrift zu wählen.
    /// </para>
    /// </summary>
    public sealed class PassText : FrameworkElement
    {
        /// <summary>Darunter liest am Beamer niemand mehr mit - kleiner wird nur, was sonst abgeschnitten wäre.</summary>
        private const double KleinsteSchrift = 8;

        private readonly TextBlock text = new() { TextWrapping = TextWrapping.Wrap };

        public PassText()
        {
            AddLogicalChild(text);
            AddVisualChild(text);
            Unloaded += (_, _) => Verlasse();
        }

        /// <summary>
        /// Gemerkt statt nachgeschlagen: beim Entladen ist die geerbte Gruppe schon weg, und ein alter Text drückte sonst für
        /// immer auf die Größe der übrigen.
        /// </summary>
        private PassGruppe? gemeldetBei;

        private void Verlasse()
        {
            gemeldetBei?.Entferne(this);
            gemeldetBei = null;
        }

        private static FrameworkPropertyMetadata Neu(object? vorgabe) => new(
            vorgabe, FrameworkPropertyMetadataOptions.AffectsMeasure, (d, _) => ((PassText)d).Uebernimm());

        public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
            nameof(Text), typeof(string), typeof(PassText), Neu(string.Empty));

        public static readonly DependencyProperty MesstextProperty = DependencyProperty.Register(
            nameof(Messtext), typeof(string), typeof(PassText), Neu(string.Empty));

        public static readonly DependencyProperty MaxSchriftProperty = DependencyProperty.Register(
            nameof(MaxSchrift), typeof(double), typeof(PassText), Neu(72d));

        public static readonly DependencyProperty MaxBreiteProperty = DependencyProperty.Register(
            nameof(MaxBreite), typeof(double), typeof(PassText), Neu(double.PositiveInfinity));

        public static readonly DependencyProperty AusrichtungProperty = DependencyProperty.Register(
            nameof(Ausrichtung), typeof(TextAlignment), typeof(PassText), Neu(TextAlignment.Center));

        public static readonly DependencyProperty FarbeProperty = DependencyProperty.Register(
            nameof(Farbe), typeof(Brush), typeof(PassText), Neu(Brushes.WhiteSmoke));

        public static readonly DependencyProperty StaerkeProperty = DependencyProperty.Register(
            nameof(Staerke), typeof(FontWeight), typeof(PassText), Neu(FontWeights.SemiBold));

        public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }

        /// <summary>
        /// Text, für den nur mitgerechnet wird. Eine noch verdeckte Antwort zählt so schon für die Größe, und die Kacheln
        /// behalten sie, wenn sie dazukommt. <b>Er steht nirgends auf dem Bildschirm</b>, auch nicht durchsichtig.
        /// </summary>
        public string Messtext { get => (string)GetValue(MesstextProperty); set => SetValue(MesstextProperty, value); }

        public double MaxSchrift { get => (double)GetValue(MaxSchriftProperty); set => SetValue(MaxSchriftProperty, value); }

        public double MaxBreite { get => (double)GetValue(MaxBreiteProperty); set => SetValue(MaxBreiteProperty, value); }

        public TextAlignment Ausrichtung { get => (TextAlignment)GetValue(AusrichtungProperty); set => SetValue(AusrichtungProperty, value); }

        public Brush Farbe { get => (Brush)GetValue(FarbeProperty); set => SetValue(FarbeProperty, value); }

        public FontWeight Staerke { get => (FontWeight)GetValue(StaerkeProperty); set => SetValue(StaerkeProperty, value); }

        /// <summary>Die gewählte Schriftgröße - nach dem Auslegen.</summary>
        public double Schrift => text.FontSize;

        protected override int VisualChildrenCount => 1;

        protected override Visual GetVisualChild(int index) => text;

        protected override System.Collections.IEnumerator LogicalChildren => new object[] { text }.GetEnumerator();

        private void Uebernimm()
        {
            text.Text = Text ?? string.Empty;
            text.TextAlignment = Ausrichtung;
            text.Foreground = Farbe;
            text.FontWeight = Staerke;
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            Uebernimm();

            var flaeche = new Size(Math.Min(availableSize.Width, MaxBreite), availableSize.Height);
            var schrift = GroessteSchrift(flaeche);

            if (PassGruppe.GetInstanz(this) is { } gruppe && !string.IsNullOrWhiteSpace(Text + Messtext))
            {
                gemeldetBei = gruppe;
                schrift = gruppe.Melde(this, schrift);
            }
            else
            {
                Verlasse();
            }

            text.FontSize = schrift;
            text.Measure(flaeche);

            return text.DesiredSize;
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            text.Arrange(new Rect(finalSize));
            return finalSize;
        }

        private double GroessteSchrift(Size flaeche)
        {
            var texte = new[] { Text, Messtext }
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => new FormattedText(
                    t, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                    new Typeface(TextElement.GetFontFamily(this), FontStyles.Normal, Staerke, FontStretches.Normal),
                    MaxSchrift, Brushes.Black, 1.0))
                .ToArray();

            if (texte.All(t => Passt(t, MaxSchrift, flaeche)))
                return MaxSchrift;

            double passt = KleinsteSchrift, zuGross = MaxSchrift;

            while (zuGross - passt > 0.5)
            {
                var mitte = (passt + zuGross) / 2;

                if (texte.All(t => Passt(t, mitte, flaeche)))
                    passt = mitte;
                else
                    zuGross = mitte;
            }

            return passt;
        }

        private static bool Passt(FormattedText t, double schrift, Size flaeche)
        {
            t.SetFontSize(schrift);

            // Zwei Einheiten Luft: der TextBlock rundet Zeilen anders als FormattedText.
            var breite = flaeche.Width - 2;

            if (!double.IsInfinity(breite))
            {
                if (breite <= 0 || t.MinWidth > breite)
                    return false;

                t.MaxTextWidth = breite;
            }

            return t.Height <= flaeche.Height;
        }
    }

    /// <summary>
    /// Eine Schriftgröße für alle <see cref="PassText"/> darunter: die kleinste, die einer von ihnen braucht. Vier Antworten in
    /// vier Größen sähen aus, als wäre eine wichtiger.
    /// </summary>
    public sealed class PassGruppe
    {
        private readonly Dictionary<PassText, double> groessen = new();

        public static readonly DependencyProperty InstanzProperty = DependencyProperty.RegisterAttached(
            "Instanz", typeof(PassGruppe), typeof(PassGruppe),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.Inherits));

        public static PassGruppe? GetInstanz(DependencyObject d) => (PassGruppe?)d.GetValue(InstanzProperty);

        public static readonly DependencyProperty AktivProperty = DependencyProperty.RegisterAttached(
            "Aktiv", typeof(bool), typeof(PassGruppe),
            new PropertyMetadata(false, (d, e) => d.SetValue(InstanzProperty, e.NewValue is true ? new PassGruppe() : null)));

        public static bool GetAktiv(DependencyObject d) => (bool)d.GetValue(AktivProperty);

        public static void SetAktiv(DependencyObject d, bool value) => d.SetValue(AktivProperty, value);

        /// <summary>Trägt ein, was dieser Text höchstens verträgt, und liefert, was für alle gilt.</summary>
        internal double Melde(PassText text, double schrift)
        {
            var vorher = groessen.Count == 0 ? double.NaN : groessen.Values.Min();
            groessen[text] = schrift;
            var jetzt = groessen.Values.Min();

            // Die eigene Größe hängt nur an der Fläche, nie an der Gruppe - deshalb kommt das nach einer Runde zur Ruhe.
            if (vorher != jetzt)
                Neu(ausser: text);

            return jetzt;
        }

        internal void Entferne(PassText text)
        {
            if (groessen.Remove(text))
                Neu(ausser: text);
        }

        private void Neu(PassText ausser)
        {
            foreach (var anderer in groessen.Keys.Where(t => !ReferenceEquals(t, ausser)))
                anderer.InvalidateMeasure();
        }
    }
}
