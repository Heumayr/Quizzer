using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;

namespace Quizzer.Views.GameViews.Sub
{
    /// <summary>
    /// Das Licht hinter der Siegerehrung am Beamer: erst wird es dunkel, dann kommt mit dem Sieger das Licht - Feuerschein,
    /// Sonnenstrahlen, Leuchtröhren oder ein goldener Scheinwerfer, je nach Animationsstil. Ersetzt Konfetti und Funken
    /// (Nutzer 2026-12-24: „die sieger animationen und die sternchen bzw. das konfetti" gefielen nicht).
    /// <para>
    /// <b>Nur große, weiche Flächen, keine Teilchen</b>, und immer hinter den Karten. Ohne Bewegung (<see cref="Bewegung.Aktiv"/>)
    /// steht dasselbe Licht still da.
    /// </para>
    /// </summary>
    public sealed partial class Lichtspiel : FrameworkElement
    {
        /// <summary>Wann der Sieger kommt, in Millisekunden ab dem Sichtbarwerden (<c>StatsContext.SiegerVersatz</c>).</summary>
        public static readonly DependencyProperty VorlaufProperty = DependencyProperty.Register(
            nameof(Vorlauf), typeof(int), typeof(Lichtspiel), new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

        public int Vorlauf
        {
            get => (int)GetValue(VorlaufProperty);
            set => SetValue(VorlaufProperty, value);
        }

        /// <summary>Statt der Siegerehrung nur das Licht am Boden, ohne Ende - für den Grund hinter dem Spielfeld, in den düsteren Stilen.</summary>
        public bool NurGlut { get; set; }

        /// <summary>Beginnt nicht von selbst, nur mit <see cref="Spiele"/> - für die Vorschau.</summary>
        public bool VonHand { get; set; }

        private readonly Stopwatch uhr = new();
        private AnimationScheme schema;
        private bool sichtbar;
        private bool laeuft;

        public Lichtspiel()
        {
            IsHitTestVisible = false;
            ClipToBounds = true;
            Loaded += (_, _) => VonSelbst();
            Unloaded += (_, _) => Halte();
            IsVisibleChanged += (_, e) =>
            {
                if (e.NewValue is true)
                    VonSelbst();
                else
                    Halte();
            };
        }

        private void VonSelbst()
        {
            if (!sichtbar && !VonHand)
                Spiele(Bewegung.Schema);
        }

        /// <summary>Beginnt von vorn, in diesem Stil.</summary>
        public void Spiele(AnimationScheme stil)
        {
            Halte();

            if (!IsLoaded || !IsVisible || NurGlut && !HatGlut(stil))
                return;

            schema = GameTheme.KnownOrShipped(stil);
            sichtbar = true;

            if (Bewegung.Aktiv)
            {
                laeuft = true;
                uhr.Restart();
                CompositionTarget.Rendering += NaechstesBild;
            }

            InvalidateVisual();
        }

        private void Halte()
        {
            sichtbar = false;

            if (!laeuft)
                return;

            // Rendering ist statisch: bliebe die Anmeldung stehen, hielte sie das geschlossene Fenster am Leben.
            laeuft = false;
            CompositionTarget.Rendering -= NaechstesBild;
            uhr.Stop();
            InvalidateVisual();
        }

        private void NaechstesBild(object? sender, EventArgs e) => InvalidateVisual();

        protected override void OnRender(DrawingContext dc)
        {
            if (!sichtbar || ActualWidth <= 0 || ActualHeight <= 0)
                return;

            // Still: ein Augenblick, in dem alles Licht schon steht.
            var zeit = laeuft ? uhr.Elapsed.TotalSeconds : 60;

            if (NurGlut)
            {
                Grundglut(dc, zeit, Weich(zeit / 2));
                return;
            }

            var seit = zeit - Vorlauf / 1000.0;
            var licht = Weich(seit / 1.1);

            // Der Saal wird dunkel, solange die uebrigen kommen; mit dem Sieger hebt sich das Dunkel wieder etwas.
            Voll(dc, Colors.Black, 0.62 * Weich(zeit / 0.7) - 0.22 * licht);

            if (schema == AnimationScheme.StarCathedral)
                Tor(dc, zeit, seit, licht);

            if (seit <= 0)
                return;

            switch (schema)
            {
                case AnimationScheme.DarkFantasy: Feuerschein(dc, seit, licht); break;
                case AnimationScheme.Neon: Leuchtroehren(dc, seit, licht); break;
                case AnimationScheme.Elegant: Scheinwerfer(dc, seit, licht); break;
                case AnimationScheme.ShadowRift: Spalt(dc, seit, licht); break;
                case AnimationScheme.StarCathedral: Fensterrose(dc, seit, licht); break;
                case AnimationScheme.Party: Sonne(dc, seit, licht); break;
            }
        }

        /// <summary>Von 0 auf 1, weich an beiden Enden.</summary>
        private static double Weich(double x)
        {
            x = Math.Clamp(x, 0, 1);
            return x * x * (3 - 2 * x);
        }
    }
}
