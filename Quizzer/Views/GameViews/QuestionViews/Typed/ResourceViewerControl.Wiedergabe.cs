using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.Views.GameViews.QuestionViews.Typed.Media;
using System.Windows;
using System.Windows.Media;

namespace Quizzer.Views.GameViews.QuestionViews.Typed
{
    /// <summary>
    /// Ton und Video am Beamer. Gestartet wird nur beim Spielleiter; der Beamer hört über
    /// <see cref="MediaPreviewCoordinator.WiedergabeGeaendert"/> zu: beim Ton schlagen die Pegel aus, ein Video läuft
    /// <b>stumm</b> mit - den Ton spielt schon das Fenster des Spielleiters, zweimal wäre es ein Echo.
    /// </summary>
    public partial class ResourceViewerControl
    {
        /// <summary>Die Datei, die gerade angezeigt wird; <c>null</c>, wenn keine da ist.</summary>
        internal string? Pfad => _currentFullPath;

        private void Wiedergabe_Loaded(object sender, RoutedEventArgs e)
        {
            MediaPreviewCoordinator.WiedergabeGeaendert -= Wiedergabe_Geaendert;
            MediaPreviewCoordinator.WiedergabeGeaendert += Wiedergabe_Geaendert;

            // Der naechste Schritt kann dasselbe Lied noch einmal zeigen, waehrend es schon laeuft.
            if (MediaPreviewCoordinator.LaufenderPfad is { } pfad)
                Wiedergabe_Geaendert(pfad, true);
        }

        private void Wiedergabe_Unloaded(object sender, RoutedEventArgs e)
        {
            MediaPreviewCoordinator.WiedergabeGeaendert -= Wiedergabe_Geaendert;
            Pegel.Laeuft = false;
        }

        private void Wiedergabe_Geaendert(string pfad, bool laeuft)
        {
            if (_currentFullPath != pfad)
                return;

            if (!IsMasterView && (DataContext as QuestionStepResource)?.ResourceTyp == ResourceType.Video)
            {
                if (laeuft)
                    spieler.Starte(stumm: true);
                else
                    spieler.Halte();
            }

            Zeige(laeuft);
        }

        private void Zeige(bool laeuft)
        {
            Pegel.Laeuft = laeuft;

            if (!laeuft)
                ZeigeVideobild(false);
        }

        /// <summary>Die Karte vor dem Abspielen: Note oder Abspielzeichen.</summary>
        private void ZeigeMedienkarte(bool video)
        {
            MedienSymbol.Visibility = Visibility.Visible;
            SymbolTon.Visibility = video ? Visibility.Collapsed : Visibility.Visible;
            SymbolVideo.Visibility = video ? Visibility.Visible : Visibility.Collapsed;
            Pegel.Laeuft = false;
            ZeigeVideobild(false);
        }

        /// <summary>
        /// Das Bild des Designs statt des gezeichneten Zeichens. Fehlt es oder lässt es sich nicht lesen, bleibt das Zeichen
        /// und es kommt kein Hinweis: der Platzhalter ist Schmuck, das Medium läuft ohne ihn genauso.
        /// </summary>
        private void ZeigePlatzhalter(string? pfad)
        {
            // LadeAktuell: im Design-Fenster wird das Bild unter demselben Namen ersetzt.
            var bild = string.IsNullOrWhiteSpace(pfad) ? null : Bildlader.LadeAktuell(pfad);

            Platzhalter.Source = bild;
            Platzhalter.Visibility = bild == null ? Visibility.Collapsed : Visibility.Visible;
            MedienSymbol.Visibility = bild == null ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>
        /// Tauscht Karte und Videobild. <c>Hidden</c> beim Spieler und nicht <c>Collapsed</c>: ein zusammengeklapptes
        /// <c>MediaElement</c> meldete sein Öffnen nicht zuverlässig.
        /// </summary>
        private void ZeigeVideobild(bool bild)
        {
            MedienKarte.Visibility = bild ? Visibility.Collapsed : Visibility.Visible;
            MediaPlayer.Visibility = bild ? Visibility.Visible : Visibility.Hidden;
        }

        private void MediaPlayer_MediaOpened(object sender, RoutedEventArgs e)
        {
            spieler.Geoeffnet();
            ZeigeVideobild(MediaPlayer.HasVideo);
        }

        private void MediaPlayer_MediaEnded(object sender, RoutedEventArgs e) => BeiEnde();

        /// <summary>Hält an und spult zurück, ohne es zu melden - das tut der <see cref="MediaPreviewCoordinator"/>.</summary>
        internal void HalteWiedergabe() => spieler.Halte();

        /// <summary>Der Schluss der Datei oder das festgelegte Ende (M52).</summary>
        private void BeiEnde()
        {
            spieler.Halte();
            Zeige(laeuft: false);
            MediaPreviewCoordinator.UnsignStartedMedia(this);
        }

        /// <summary>Runde Ecken in der Größe, in der das Bild wirklich liegt - ein <c>Border</c> schneidet sein Kind nicht rund ab.</summary>
        private void RundeEcken(object sender, SizeChangedEventArgs e)
        {
            if (sender is UIElement bild)
                bild.Clip = new RectangleGeometry(new Rect(e.NewSize), 16, 16);
        }
    }
}
