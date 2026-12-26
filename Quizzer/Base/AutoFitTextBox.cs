using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Quizzer.Base
{
    public static class AutoFitTextBox
    {
        public static readonly DependencyProperty IsEnabledProperty =
            DependencyProperty.RegisterAttached(
                "IsEnabled",
                typeof(bool),
                typeof(AutoFitTextBox),
                new PropertyMetadata(false, OnIsEnabledChanged));

        public static void SetIsEnabled(DependencyObject d, bool value) => d.SetValue(IsEnabledProperty, value);

        public static bool GetIsEnabled(DependencyObject d) => (bool)d.GetValue(IsEnabledProperty);

        public static readonly DependencyProperty MinFontSizeProperty =
            DependencyProperty.RegisterAttached(
                "MinFontSize",
                typeof(double),
                typeof(AutoFitTextBox),
                new PropertyMetadata(8d));

        public static void SetMinFontSize(DependencyObject d, double value) => d.SetValue(MinFontSizeProperty, value);

        public static double GetMinFontSize(DependencyObject d) => (double)d.GetValue(MinFontSizeProperty);

        public static readonly DependencyProperty MaxFontSizeProperty =
            DependencyProperty.RegisterAttached(
                "MaxFontSize",
                typeof(double),
                typeof(AutoFitTextBox),
                new PropertyMetadata(22d));

        public static void SetMaxFontSize(DependencyObject d, double value) => d.SetValue(MaxFontSizeProperty, value);

        public static double GetMaxFontSize(DependencyObject d) => (double)d.GetValue(MaxFontSizeProperty);

        private static readonly DependencyProperty IsQueuedProperty =
            DependencyProperty.RegisterAttached(
                "IsQueued",
                typeof(bool),
                typeof(AutoFitTextBox),
                new PropertyMetadata(false));

        private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not TextBox tb) return;

            if ((bool)e.NewValue)
            {
                tb.Loaded += Tb_OnChanged;
                tb.SizeChanged += Tb_OnChanged;
                tb.TextChanged += Tb_OnChanged;

                ScheduleUpdate(tb);
            }
            else
            {
                tb.Loaded -= Tb_OnChanged;
                tb.SizeChanged -= Tb_OnChanged;
                tb.TextChanged -= Tb_OnChanged;
            }
        }

        private static void Tb_OnChanged(object? sender, EventArgs e)
        {
            if (sender is TextBox tb) ScheduleUpdate(tb);
        }

        /// <summary>Laden, Größe und Text melden sich beim Aufbau kurz nacheinander - gerechnet wird einmal.</summary>
        private static void ScheduleUpdate(TextBox tb)
        {
            if ((bool)tb.GetValue(IsQueuedProperty)) return;

            tb.SetValue(IsQueuedProperty, true);
            tb.Dispatcher.BeginInvoke(new Action(() =>
            {
                tb.SetValue(IsQueuedProperty, false);
                UpdateFontSize(tb);
            }), DispatcherPriority.Background);
        }

        /// <summary>
        /// Sucht die größte Schrift, mit der der Text ins Feld passt. Gemessen wird der Text selbst, nicht das Feld: jede
        /// Probe über <c>UpdateLayout</c> legte das ganze Fenster neu aus (M75, FP4).
        /// </summary>
        private static void UpdateFontSize(TextBox tb)
        {
            if (!tb.IsLoaded || tb.ActualWidth <= 0 || tb.ActualHeight <= 0) return;

            // Nur am Wort umbrechen: ein zu langes Wort macht die Schrift kleiner, statt mitten im Wort zu brechen
            if (tb.TextWrapping == TextWrapping.Wrap)
                tb.TextWrapping = TextWrapping.WrapWithOverflow;

            double min = Math.Max(1, GetMinFontSize(tb));
            double max = Math.Max(min, GetMaxFontSize(tb));

            tb.FontSize = LargestFitting(tb, min, max);
        }

        private static double LargestFitting(TextBox tb, double min, double max)
        {
            if (string.IsNullOrEmpty(tb.Text) || Fits(tb, max)) return max;

            double best = min;
            double lo = min;
            double hi = max;

            while (hi - lo > 0.25)
            {
                double mid = (lo + hi) / 2.0;
                if (Fits(tb, mid))
                {
                    best = mid;
                    lo = mid;
                }
                else
                {
                    hi = mid;
                }
            }

            return best;
        }

        private static bool Fits(TextBox tb, double fontSize)
        {
            double width = tb.ActualWidth - tb.Padding.Left - tb.Padding.Right - tb.BorderThickness.Left - tb.BorderThickness.Right - TextInset;
            double height = tb.ActualHeight - tb.Padding.Top - tb.Padding.Bottom - tb.BorderThickness.Top - tb.BorderThickness.Bottom;

            if (width <= 0 || height <= 0) return false;

            var text = new FormattedText(
                // Eine leere letzte Zeile zählt im Feld mit, in der Messung nicht.
                tb.Text.EndsWith('\n') ? tb.Text + " " : tb.Text,
                CultureInfo.CurrentUICulture,
                tb.FlowDirection,
                new Typeface(tb.FontFamily, tb.FontStyle, tb.FontWeight, tb.FontStretch),
                fontSize,
                Brushes.Black,
                null,
                TextOptions.GetTextFormattingMode(tb),
                VisualTreeHelper.GetDpi(tb).PixelsPerDip);

            // MinWidth ist das längste Wort.
            if (text.MinWidth > width) return false;

            text.MaxTextWidth = width;

            return text.Height <= height;
        }

        /// <summary>Was <c>TextBox</c> links und rechts vom Text freihält (je 2), dazu 1 gegen Rundung.</summary>
        private const double TextInset = 5;
    }
}
