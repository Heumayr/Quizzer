using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Quizzer.Base
{
    /// <summary>Wie ein Element hereinkommt.</summary>
    public enum BewegungsStil
    {
        /// <summary>Nur einblenden.</summary>
        Blenden,

        /// <summary>Einblenden und ein Stück von unten heraufgleiten.</summary>
        Gleiten,

        /// <summary>Einblenden und aus leicht verkleinert auf volle Größe.</summary>
        Zoomen,

        /// <summary>Deutlich kleiner herein, über die volle Größe hinaus und zurück - für die Augenblicke, auf die alle schauen.</summary>
        Springen,

        /// <summary>Der Sieger der Siegerehrung: der eine große, langsame Auftritt, zu dem das <c>Lichtspiel</c> aufgeht.</summary>
        Kroenen,
    }

    /// <summary>
    /// Die Bewegungen in den Abläufen (Nutzerwunsch 2026-10-21: „generell können in Abläufe
    /// Animation eingebaut werden ... passend ohne den Spielfluss zu stören").
    /// <para>
    /// <b>Die Regeln, an die sich jede Stelle hält:</b> kurz (Auftritte bis 0,8 s je nach Animationsstil, seit dem Wunsch nach mehr
    /// Dynamik vom 2026-12-24 auch gestaffelt über <c>Versatz</c>), nie blockierend - es wird
    /// nur Deckkraft und <c>RenderTransform</c> bewegt, nie Layout, und keine Eingabe wartet -, nur
    /// bei einem echten Wechsel, nie in Schleife. Und abschaltbar: <see cref="Aktiv"/> folgt dem
    /// Schalter in den Einstellungen <b>und</b> Windows ("Animationen in Windows anzeigen").
    /// </para>
    /// <para>
    /// <b>Attached Properties statt Storyboards in jeder Ansicht:</b> so steht die Dauer an einer
    /// Stelle, und der Schalter wirkt überall gleich. Eine Ansicht sagt nur <i>dass</i> und
    /// <i>wie</i> sich etwas bewegt.
    /// </para>
    /// </summary>
    public static class Bewegung
    {
        /// <summary>
        /// Der Animationsstil des Designs, mit dem gerade gezeichnet wird. Gesetzt von <c>ThemeBrushes</c> zusammen mit
        /// dessen Pinseln - wie sich etwas je Stil bewegt, steht in <see cref="Bewegungsablauf"/>.
        /// </summary>
        public static AnimationScheme Schema { get; set; } = GameTheme.ShippedAnimationScheme;

        private static readonly IEasingFunction Auslaufend = Gefroren(new CubicEase { EasingMode = EasingMode.EaseOut });

        private static bool? aktiv;

        /// <summary>
        /// Ob überhaupt bewegt wird: der eigene Schalter (<c>UserSettings.Animationen</c>) und die
        /// Windows-Einstellung. Wer am Rechner Animationen abgeschaltet hat, will sie auch hier nicht.
        /// </summary>
        public static bool Aktiv
        {
            get => aktiv ??= DataModels.UserSettings.Load().Animationen && SystemParameters.ClientAreaAnimation;
            set => aktiv = value;
        }

        // --- Einblenden, sobald das Element sichtbar wird ---

        public static readonly DependencyProperty EinblendenProperty = DependencyProperty.RegisterAttached(
            "Einblenden", typeof(bool), typeof(Bewegung), new PropertyMetadata(false, EinblendenGeaendert));

        public static bool GetEinblenden(DependencyObject d) => (bool)d.GetValue(EinblendenProperty);

        public static void SetEinblenden(DependencyObject d, bool value) => d.SetValue(EinblendenProperty, value);

        public static readonly DependencyProperty StilProperty = DependencyProperty.RegisterAttached(
            "Stil", typeof(BewegungsStil), typeof(Bewegung), new PropertyMetadata(BewegungsStil.Gleiten));

        public static BewegungsStil GetStil(DependencyObject d) => (BewegungsStil)d.GetValue(StilProperty);

        public static void SetStil(DependencyObject d, BewegungsStil value) => d.SetValue(StilProperty, value);

        /// <summary>
        /// Wartezeit in Millisekunden vor dem Auftritt - damit Zellen und Karten nacheinander kommen. Bis dahin ist das
        /// Element unsichtbar, aber schon ausgelegt und bedienbar.
        /// </summary>
        public static readonly DependencyProperty VersatzProperty = DependencyProperty.RegisterAttached(
            "Versatz", typeof(int), typeof(Bewegung), new PropertyMetadata(0));

        public static int GetVersatz(DependencyObject d) => (int)d.GetValue(VersatzProperty);

        public static void SetVersatz(DependencyObject d, int value) => d.SetValue(VersatzProperty, value);

        private static void EinblendenGeaendert(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not FrameworkElement element)
                return;

            element.IsVisibleChanged -= SichtbarGeworden;
            element.Loaded -= Geladen;

            if (e.NewValue is true)
            {
                element.IsVisibleChanged += SichtbarGeworden;
                element.Loaded += Geladen;
            }
        }

        private static void Geladen(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement element && element.IsVisible)
                Auftritt(element, GetStil(element));
        }

        private static void SichtbarGeworden(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (sender is FrameworkElement element && e.NewValue is true && element.IsLoaded)
                Auftritt(element, GetStil(element));
        }

        // --- Einblenden nur, wenn eine Bedingung beim Laden gilt (etwa: diese Kachel ist neu) ---

        public static readonly DependencyProperty EinblendenWennProperty = DependencyProperty.RegisterAttached(
            "EinblendenWenn", typeof(bool), typeof(Bewegung), new PropertyMetadata(false, EinblendenWennGeaendert));

        public static bool GetEinblendenWenn(DependencyObject d) => (bool)d.GetValue(EinblendenWennProperty);

        public static void SetEinblendenWenn(DependencyObject d, bool value) => d.SetValue(EinblendenWennProperty, value);

        private static void EinblendenWennGeaendert(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not FrameworkElement element || e.NewValue is not true)
                return;

            if (element.IsLoaded)
                Auftritt(element, GetStil(element));
            else
                element.Loaded += EinmalGeladen;
        }

        private static void EinmalGeladen(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement element)
                return;

            element.Loaded -= EinmalGeladen;

            if (GetEinblendenWenn(element))
                Auftritt(element, GetStil(element));
        }

        // --- Kurz aufblenden, wenn sich ein Wert ändert (etwa: der nächste Schritt) ---

        public static readonly DependencyProperty BeiWechselProperty = DependencyProperty.RegisterAttached(
            "BeiWechsel", typeof(object), typeof(Bewegung), new PropertyMetadata(null, WertGewechselt));

        public static object? GetBeiWechsel(DependencyObject d) => d.GetValue(BeiWechselProperty);

        public static void SetBeiWechsel(DependencyObject d, object? value) => d.SetValue(BeiWechselProperty, value);

        private static void WertGewechselt(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            // Der erste Wert ist kein Wechsel - beim Aufbau soll nichts zucken.
            if (d is FrameworkElement element && element.IsLoaded && e.OldValue != null && !Equals(e.OldValue, e.NewValue))
                Auftritt(element, BewegungsStil.Blenden, TimeSpan.FromMilliseconds(180));
        }

        // --- Ein kurzer Puls, wenn ein Zustand eintritt (etwa: Zelle gerade abgeschlossen) ---

        public static readonly DependencyProperty PulsProperty = DependencyProperty.RegisterAttached(
            "Puls", typeof(bool), typeof(Bewegung), new PropertyMetadata(false, PulsGeaendert));

        public static bool GetPuls(DependencyObject d) => (bool)d.GetValue(PulsProperty);

        public static void SetPuls(DependencyObject d, bool value) => d.SetValue(PulsProperty, value);

        private static void PulsGeaendert(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            // Nur der Uebergang falsch -> wahr an einem schon stehenden Element. Beim Laden eines
            // Spiels mit lauter erledigten Zellen pulsiert so nichts.
            if (d is FrameworkElement element && e.OldValue is false && e.NewValue is true)
                Pulsiere(element, 1.08);
        }

        // --- Der Puls beim Laden, wenn eine Bedingung gilt (etwa: diese Antwort ist die richtige) ---

        public static readonly DependencyProperty PulsWennProperty = DependencyProperty.RegisterAttached(
            "PulsWenn", typeof(bool), typeof(Bewegung), new PropertyMetadata(false, (d, e) =>
            {
                if (e.NewValue is true)
                    BeimLaden(d, element => Pulsiere(element, 1.05));
            }));

        public static bool GetPulsWenn(DependencyObject d) => (bool)d.GetValue(PulsWennProperty);

        public static void SetPulsWenn(DependencyObject d, bool value) => d.SetValue(PulsWennProperty, value);

        // --- Von einer Deckkraft auf die eigene, beim Laden (etwa: falsche Antworten treten zurück). NaN: nichts tun ---

        public static readonly DependencyProperty BlendeVonProperty = DependencyProperty.RegisterAttached(
            "BlendeVon", typeof(double), typeof(Bewegung), new PropertyMetadata(double.NaN, (d, e) =>
            {
                if (e.NewValue is double von && !double.IsNaN(von))
                    BeimLaden(d, element =>
                    {
                        if (Aktiv)
                            element.BeginAnimation(UIElement.OpacityProperty, Verlauf(
                                von, element.Opacity, TimeSpan.Zero, Bewegungsablauf.Zu(Schema).Dauer, Auslaufend, FillBehavior.Stop));
                    });
            }));

        public static double GetBlendeVon(DependencyObject d) => (double)d.GetValue(BlendeVonProperty);

        public static void SetBlendeVon(DependencyObject d, double value) => d.SetValue(BlendeVonProperty, value);

        // --- Von einem anderen Platz im Raster herüber, beim Laden (die Reihenfolge ordnet sich bei der Auflösung). In Feldern ---

        /// <summary>Erst liest man den richtigen Platz an der Kachel, dann geht sie dorthin.</summary>
        internal static readonly TimeSpan WandernWarten = TimeSpan.FromMilliseconds(500);

        private static readonly IEasingFunction Wandernd = Gefroren(new CubicEase { EasingMode = EasingMode.EaseInOut });

        public static readonly DependencyProperty WandertVonProperty = DependencyProperty.RegisterAttached(
            "WandertVon", typeof(Vector), typeof(Bewegung), new PropertyMetadata(default(Vector), (d, e) =>
            {
                if (e.NewValue is Vector { LengthSquared: > 0 } felder)
                    BeimLaden(d, element => Wandere(element, felder));
            }));

        public static Vector GetWandertVon(DependencyObject d) => (Vector)d.GetValue(WandertVonProperty);

        public static void SetWandertVon(DependencyObject d, Vector value) => d.SetValue(WandertVonProperty, value);

        /// <summary>Ein Feld ist so groß wie das Element samt Rand - im gleichmäßigen Raster sind alle Felder gleich.</summary>
        private static void Wandere(FrameworkElement element, Vector felder)
        {
            if (!Aktiv || Verschiebung(element) is not { } schub)
                return;

            var breite = element.ActualWidth + element.Margin.Left + element.Margin.Right;
            var hoehe = element.ActualHeight + element.Margin.Top + element.Margin.Bottom;
            var dauer = Bewegungsablauf.Zu(Schema).WanderDauer;

            schub.BeginAnimation(TranslateTransform.XProperty, Verlauf(felder.X * breite, 0, WandernWarten, dauer, Wandernd));
            schub.BeginAnimation(TranslateTransform.YProperty, Verlauf(felder.Y * hoehe, 0, WandernWarten, dauer, Wandernd));
        }

        private static void BeimLaden(DependencyObject d, Action<FrameworkElement> tu)
        {
            if (d is not FrameworkElement element)
                return;

            if (element.IsLoaded)
            {
                tu(element);
                return;
            }

            void Einmal(object sender, RoutedEventArgs e)
            {
                element.Loaded -= Einmal;
                tu(element);
            }

            element.Loaded += Einmal;
        }

        // --- Derselbe Puls bei jedem neuen Wert (etwa: die letzten Sekunden des Countdowns) ---

        public static readonly DependencyProperty PulsBeiWechselProperty = DependencyProperty.RegisterAttached(
            "PulsBeiWechsel", typeof(object), typeof(Bewegung), new PropertyMetadata(null, PulsWertGewechselt));

        public static object? GetPulsBeiWechsel(DependencyObject d) => d.GetValue(PulsBeiWechselProperty);

        public static void SetPulsBeiWechsel(DependencyObject d, object? value) => d.SetValue(PulsBeiWechselProperty, value);

        private static void PulsWertGewechselt(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            // Der erste Wert ist kein Wechsel, ein weggefallener auch nicht.
            if (d is FrameworkElement element && e.OldValue != null && e.NewValue != null)
                Pulsiere(element, 1.18);
        }

        private static void Pulsiere(FrameworkElement element, double spitze)
        {
            if (!element.IsLoaded || !Aktiv)
                return;

            var skala = Skala(element);

            if (skala == null)
                return;

            var puls = new DoubleAnimationUsingKeyFrames { Duration = new Duration(TimeSpan.FromMilliseconds(420)) };
            puls.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            puls.KeyFrames.Add(new EasingDoubleKeyFrame(spitze, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(160)), Auslaufend));
            puls.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(420)), Auslaufend));
            puls.Freeze();

            skala.BeginAnimation(ScaleTransform.ScaleXProperty, puls);
            skala.BeginAnimation(ScaleTransform.ScaleYProperty, puls);
        }

        // --- Die eine Stelle, die bewegt ---

        /// <summary>
        /// Der Auftritt: Deckkraft von 0 auf den Wert, den das Element hat, dazu Gleiten oder Zoom.
        /// <para>
        /// <b>Die Deckkraft wird nicht festgehalten</b> (<c>FillBehavior.Stop</c>, danach der
        /// eigene Wert): sonst ueberstimmte die Animation fuer immer eine Bindung auf
        /// <c>Opacity</c>, etwa <c>SlotOpacity</c> der Antwortkacheln.
        /// </para>
        /// <para>
        /// <paramref name="schema"/> nur für die Vorschau im Design-Fenster - sonst gilt <see cref="Schema"/>.
        /// </para>
        /// </summary>
        public static void Auftritt(FrameworkElement element, BewegungsStil stil, TimeSpan? dauer = null, AnimationScheme? schema = null)
        {
            if (!Aktiv)
                return;

            var ablauf = Bewegungsablauf.Zu(schema ?? Schema);
            var zeit = dauer ?? stil switch
            {
                BewegungsStil.Springen => ablauf.SprungDauer,
                BewegungsStil.Kroenen => ablauf.KroenungDauer,
                _ => ablauf.Dauer,
            };
            var versatz = TimeSpan.FromMilliseconds(Math.Max(0, GetVersatz(element)));
            var ziel = element.Opacity;

            if (ziel > 0)
            {
                var blende = ablauf.Flackert && stil != BewegungsStil.Blenden
                    ? Flackern(ziel, versatz, zeit)
                    : Verlauf(0, ziel, versatz, zeit, ablauf.Kurve, FillBehavior.Stop);
                element.BeginAnimation(UIElement.OpacityProperty, blende);
            }

            switch (stil)
            {
                case BewegungsStil.Gleiten when Verschiebung(element) is { } schub:
                    {
                        var gleiten = Verlauf(ablauf.GleitenVon, 0, versatz, zeit, ablauf.Kurve);
                        schub.BeginAnimation(TranslateTransform.YProperty, gleiten);
                        break;
                    }

                case BewegungsStil.Zoomen when Skala(element) is { } skala:
                    {
                        var zoom = Verlauf(ablauf.ZoomVon, 1, versatz, zeit, ablauf.Kurve);
                        skala.BeginAnimation(ScaleTransform.ScaleXProperty, zoom);
                        skala.BeginAnimation(ScaleTransform.ScaleYProperty, zoom);
                        break;
                    }

                case BewegungsStil.Springen or BewegungsStil.Kroenen when Skala(element) is { } skala:
                    {
                        var sprung = Verlauf(stil == BewegungsStil.Kroenen ? ablauf.KroenungVon : ablauf.SprungVon, 1, versatz, zeit, ablauf.SprungKurve);
                        skala.BeginAnimation(ScaleTransform.ScaleXProperty, sprung);
                        skala.BeginAnimation(ScaleTransform.ScaleYProperty, sprung);
                        break;
                    }
            }
        }

        /// <summary>
        /// Von-nach-Verlauf mit Wartezeit. Der Anfangswert steht schon während des Wartens - mit <c>BeginTime</c> stünde das
        /// Element bis dahin sichtbar da und verschwände erst zum Auftritt.
        /// </summary>
        internal static DoubleAnimationUsingKeyFrames Verlauf(double von, double bis, TimeSpan versatz, TimeSpan zeit, IEasingFunction easing,
            FillBehavior danach = FillBehavior.HoldEnd)
        {
            var verlauf = new DoubleAnimationUsingKeyFrames { Duration = new Duration(versatz + zeit), FillBehavior = danach };
            verlauf.KeyFrames.Add(new DiscreteDoubleKeyFrame(von, KeyTime.FromTimeSpan(TimeSpan.Zero)));

            if (versatz > TimeSpan.Zero)
                verlauf.KeyFrames.Add(new DiscreteDoubleKeyFrame(von, KeyTime.FromTimeSpan(versatz)));

            verlauf.KeyFrames.Add(new EasingDoubleKeyFrame(bis, KeyTime.FromTimeSpan(versatz + zeit), easing));
            verlauf.Freeze();
            return verlauf;
        }

        /// <summary>Wie eine Leuchtröhre: an, fast aus, an. Nur ein Wechsel je Auftritt - schnelles Flackern kann Anfälle auslösen.</summary>
        internal static DoubleAnimationUsingKeyFrames Flackern(double ziel, TimeSpan versatz, TimeSpan zeit)
        {
            var verlauf = new DoubleAnimationUsingKeyFrames { Duration = new Duration(versatz + zeit), FillBehavior = FillBehavior.Stop };
            verlauf.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            verlauf.KeyFrames.Add(new DiscreteDoubleKeyFrame(ziel, KeyTime.FromTimeSpan(versatz + zeit * 0.15)));
            verlauf.KeyFrames.Add(new DiscreteDoubleKeyFrame(ziel * 0.3, KeyTime.FromTimeSpan(versatz + zeit * 0.35)));
            verlauf.KeyFrames.Add(new LinearDoubleKeyFrame(ziel, KeyTime.FromTimeSpan(versatz + zeit)));
            verlauf.Freeze();
            return verlauf;
        }

        /// <summary>
        /// Die Verschiebung des Elements - angelegt, wenn es noch keine Transformation hat.
        /// <b>Eine fremde Transformation wird nicht angefasst</b>: dann nur Blenden.
        /// </summary>
        private static TranslateTransform? Verschiebung(FrameworkElement element)
        {
            switch (element.RenderTransform)
            {
                case TranslateTransform eigene when !eigene.IsFrozen:
                    return eigene;

                case Transform t when t == Transform.Identity || t.Value.IsIdentity && t.IsFrozen:
                    var neu = new TranslateTransform();
                    element.RenderTransform = neu;
                    return neu;

                default:
                    return null;
            }
        }

        private static ScaleTransform? Skala(FrameworkElement element)
        {
            switch (element.RenderTransform)
            {
                case ScaleTransform eigene when !eigene.IsFrozen:
                    return eigene;

                case Transform t when t == Transform.Identity || t.Value.IsIdentity && t.IsFrozen:
                    var neu = new ScaleTransform(1, 1);
                    element.RenderTransformOrigin = new Point(0.5, 0.5);
                    element.RenderTransform = neu;
                    return neu;

                default:
                    return null;
            }
        }

        internal static T Gefroren<T>(T freezable) where T : Freezable
        {
            freezable.Freeze();
            return freezable;
        }
    }
}
