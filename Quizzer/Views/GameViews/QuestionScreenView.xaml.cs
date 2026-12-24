using Quizzer.Base;
using Quizzer.Base.Beamer;
using Quizzer.Views.GameViews.QuestionViews;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace Quizzer.Views.GameViews
{
    /// <summary>
    /// Die Frageanzeige des Beamers - geteilt zwischen dem Spielerfenster und der Vorschau im
    /// Frageneditor.
    /// <para>
    /// Hier im Code steht nur der Übergang zwischen den Schritten: vor dem Wechsel ein Bild des alten Inhalts, danach geht dieses
    /// Bild, während der echte neue Inhalt kommt. Der neue Schritt steht sofort fertig im Baum - ein schneller zweiter Klick
    /// wartet auf nichts.
    /// </para>
    /// </summary>
    public partial class QuestionScreenView : UserControl
    {
        private SchrittwechselArt art;
        private int richtung = 1;
        private RenderTargetBitmap? altesBild;
        private Rect altePlatz;
        private double alteSchrift;

        public QuestionScreenView()
        {
            InitializeComponent();
            DataContextChanged += Verbinde;
        }

        private void Verbinde(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.OldValue is GamePlayerViewModel alt)
            {
                alt.SchrittWechselt -= VorDemWechsel;
                alt.SchrittGewechselt -= NachDemWechsel;
            }

            if (e.NewValue is GamePlayerViewModel neu)
            {
                neu.SchrittWechselt += VorDemWechsel;
                neu.SchrittGewechselt += NachDemWechsel;
            }
        }

        private void VorDemWechsel(QuestionStepViewContext? alt, QuestionStepViewContext? neu)
        {
            // Der Zugriffstest zuerst: ein ViewModel ohne Fenster darf den Schritt auch von einem anderen Thread setzen.
            if (!CheckAccess())
                return;

            art = Bewegung.Aktiv && IsLoaded && Flaeche.IsVisible ? Schrittwechsel.Art(alt, neu) : SchrittwechselArt.Keiner;
            altesBild = null;

            if (art == SchrittwechselArt.Keiner)
                return;

            richtung = Schrittwechsel.Richtung(alt!, neu!);

            if (Inhalt.ActualWidth < 1 || Inhalt.ActualHeight < 1)
            {
                art = SchrittwechselArt.Keiner;
                return;
            }

            altePlatz = Inhalt.TransformToAncestor(Flaeche).TransformBounds(new Rect(Inhalt.RenderSize));
            alteSchrift = FrageText.Schrift;

            altesBild = Ablichten(Inhalt);
        }

        private void NachDemWechsel()
        {
            if (!CheckAccess() || art == SchrittwechselArt.Keiner)
                return;

            var was = art;
            art = SchrittwechselArt.Keiner;

            // Jetzt auslegen, nicht erst im naechsten Durchgang: sonst staende der neue Inhalt ein Bild lang schon am Ziel.
            Flaeche.UpdateLayout();

            var ablauf = Schrittablauf.Zu(Bewegung.Schema);

            switch (was)
            {
                case SchrittwechselArt.FrageNachOben:
                    FrageWandert(ablauf);

                    // Bauen die Schritte auf, bewegt sich die erste Kachel von selbst.
                    if (DataContext is GamePlayerViewModel { QuestionStepViewContext: { } neu } && !Schrittwechsel.BautAuf(neu))
                        InhaltKommt(ablauf, ablauf.WegKommen);

                    break;

                case SchrittwechselArt.Blaettern:
                    AltesGeht(ablauf, ablauf.WegGehen, ablauf.GroesseGehen);
                    InhaltKommt(ablauf, ablauf.WegKommen);
                    break;

                case SchrittwechselArt.Ueberblenden:
                    AltesGeht(ablauf, 0, 1);
                    InhaltKommt(ablauf with { GroesseKommen = 1, Warten = TimeSpan.Zero }, 0);
                    break;
            }
        }

        /// <summary>
        /// Die große Frage schrumpft auf die Schriftgröße der Kopfzeile, gleitet an deren Platz und geht dort in sie über.
        /// </summary>
        private void FrageWandert(Schrittablauf ablauf)
        {
            Abgang.Children.Clear();

            if (Kopf.Visibility != Visibility.Visible || Kopf.ActualHeight < 1 || alteSchrift <= 0)
                return;

            var dauer = ablauf.Kommen;
            var ziel = Kopf.TransformToAncestor(Flaeche).TransformBounds(new Rect(Kopf.RenderSize));
            var hoehe = ziel.Top + ziel.Height / 2 - (altePlatz.Top + altePlatz.Height / 2);
            var (bild, skala, schub) = AltesBild();

            Bewege(skala, ScaleTransform.ScaleXProperty, 1, KopfText.Schrift / alteSchrift, TimeSpan.Zero, dauer, Gleitend);
            Bewege(skala, ScaleTransform.ScaleYProperty, 1, KopfText.Schrift / alteSchrift, TimeSpan.Zero, dauer, Gleitend);
            Bewege(schub, TranslateTransform.YProperty, 0, hoehe, TimeSpan.Zero, dauer, Gleitend);
            Verschwindet(bild, dauer * 0.5, dauer * 0.4);

            Kopf.BeginAnimation(OpacityProperty, Bewegung.Verlauf(0, 1, dauer * 0.45, dauer * 0.4, Sanft, FillBehavior.Stop));
        }

        private void InhaltKommt(Schrittablauf ablauf, double weg)
        {
            Setze(InhaltGroesse, InhaltWeg);

            Bewege(InhaltWeg, TranslateTransform.XProperty, weg * richtung, 0, ablauf.Warten, ablauf.Kommen, ablauf.Kurve);
            Bewege(InhaltGroesse, ScaleTransform.ScaleXProperty, ablauf.GroesseKommen, 1, ablauf.Warten, ablauf.Kommen, ablauf.Kurve);
            Bewege(InhaltGroesse, ScaleTransform.ScaleYProperty, ablauf.GroesseKommen, 1, ablauf.Warten, ablauf.Kommen, ablauf.Kurve);

            Inhalt.BeginAnimation(OpacityProperty, ablauf.Flackert
                ? Bewegung.Flackern(1, ablauf.Warten, ablauf.Kommen)
                : Bewegung.Verlauf(0, 1, ablauf.Warten, ablauf.Kommen * 0.7, Sanft, FillBehavior.Stop));
        }

        private void AltesGeht(Schrittablauf ablauf, double weg, double groesse)
        {
            Abgang.Children.Clear();

            if (altesBild == null)
                return;

            var (bild, skala, schub) = AltesBild();

            Bewege(schub, TranslateTransform.XProperty, 0, -weg * richtung, TimeSpan.Zero, ablauf.Gehen, Anlaufend);
            Bewege(skala, ScaleTransform.ScaleXProperty, 1, groesse, TimeSpan.Zero, ablauf.Gehen, Anlaufend);
            Bewege(skala, ScaleTransform.ScaleYProperty, 1, groesse, TimeSpan.Zero, ablauf.Gehen, Anlaufend);
            Verschwindet(bild, TimeSpan.Zero, ablauf.Gehen);
        }

        /// <summary>Stellt das Bild des alten Schritts genau dorthin, wo er stand.</summary>
        private (Image Bild, ScaleTransform Skala, TranslateTransform Schub) AltesBild()
        {
            var skala = new ScaleTransform();
            var schub = new TranslateTransform();
            var bild = new Image
            {
                Source = altesBild,
                Stretch = Stretch.Fill,
                Width = altePlatz.Width,
                Height = altePlatz.Height,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new TransformGroup { Children = { skala, schub } },
            };
            altesBild = null;

            Canvas.SetLeft(bild, altePlatz.Left);
            Canvas.SetTop(bild, altePlatz.Top);
            Abgang.Children.Add(bild);

            return (bild, skala, schub);
        }

        private void Verschwindet(Image bild, TimeSpan warten, TimeSpan dauer)
        {
            var blende = Bewegung.Verlauf(1, 0, warten, dauer, Sanft).Clone();
            blende.Completed += (_, _) => Abgang.Children.Remove(bild);
            bild.BeginAnimation(OpacityProperty, blende);
        }

        private static readonly IEasingFunction Sanft = Bewegung.Gefroren(new SineEase { EasingMode = EasingMode.EaseInOut });
        private static readonly IEasingFunction Gleitend = Bewegung.Gefroren(new CubicEase { EasingMode = EasingMode.EaseInOut });
        private static readonly IEasingFunction Anlaufend = Bewegung.Gefroren(new CubicEase { EasingMode = EasingMode.EaseIn });

        private static void Bewege(Animatable ziel, DependencyProperty was, double von, double bis, TimeSpan warten, TimeSpan dauer, IEasingFunction kurve)
        {
            if (von != bis)
                ziel.BeginAnimation(was, Bewegung.Verlauf(von, bis, warten, dauer, kurve, FillBehavior.HoldEnd));
        }

        /// <summary>Hält laufende Bewegungen an und stellt auf „an seinem Platz".</summary>
        private static void Setze(ScaleTransform groesse, TranslateTransform weg)
        {
            groesse.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            groesse.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            weg.BeginAnimation(TranslateTransform.XProperty, null);
            weg.BeginAnimation(TranslateTransform.YProperty, null);
        }

        /// <summary>
        /// Ein Bild des Elements, wie es gerade steht. Drei Viertel der Auflösung genügen: es ist höchstens einen Augenblick
        /// und in Bewegung zu sehen, und der Klick soll nicht stocken.
        /// </summary>
        private RenderTargetBitmap Ablichten(FrameworkElement element)
        {
            var flaeche = new Rect(element.RenderSize);
            var punkte = VisualTreeHelper.GetDpi(this).DpiScaleX * Math.Min(1, Buehne.Faktor(RenderSize)) * 0.75;

            var zeichnung = new DrawingVisual();

            using (var dc = zeichnung.RenderOpen())
            {
                dc.DrawRectangle(
                    new VisualBrush(element) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = flaeche, Stretch = Stretch.Fill },
                    null, flaeche);
            }

            var bild = new RenderTargetBitmap(
                Math.Max(1, (int)(flaeche.Width * punkte)), Math.Max(1, (int)(flaeche.Height * punkte)),
                96 * punkte, 96 * punkte, PixelFormats.Pbgra32);

            bild.Render(zeichnung);
            bild.Freeze();

            return bild;
        }
    }
}
