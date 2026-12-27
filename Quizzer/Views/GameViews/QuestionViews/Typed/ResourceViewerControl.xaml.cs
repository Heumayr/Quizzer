using Quizzer.Base;
using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Models.Base;
using Quizzer.Views.GameViews.QuestionViews.Typed.Media;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace Quizzer.Views.GameViews.QuestionViews.Typed
{
    public partial class ResourceViewerControl : UserControlStepViewBase
    {
        private string? _currentFullPath;
        private string? _lastRefreshKey;
        private readonly Ausschnittspieler spieler;

        private static readonly Bildvorrat Bilder = new(256L * 1024 * 1024, pfad => Bildlader.Lade(pfad));

        /// <summary>Ein Test setzt sein eigenes ein, um zu sehen, welche Ansicht ihre Datei öffnet.</summary>
        internal static Func<MediaElement, IMedienlaufwerk> NeuesLaufwerk { get; set; } = element => new MediaElementLaufwerk(element);

        public ResourceViewerControl()
        {
            InitializeComponent();
            spieler = new(NeuesLaufwerk(MediaPlayer), BeiEnde);
            DataContextChanged += ResourceViewerControl_DataContextChanged;
            Loaded += Wiedergabe_Loaded;
            Unloaded += Wiedergabe_Unloaded;
        }

        public string? RootFolder
        {
            get => (string?)GetValue(RootFolderProperty);
            set => SetValue(RootFolderProperty, value);
        }

        public static readonly DependencyProperty RootFolderProperty =
            DependencyProperty.Register(
                nameof(RootFolder),
                typeof(string),
                typeof(ResourceViewerControl),
                new PropertyMetadata(null, OnRootFolderChanged));

        public string? AudioPlaceholderFile
        {
            get => (string?)GetValue(AudioPlaceholderFileProperty);
            set => SetValue(AudioPlaceholderFileProperty, value);
        }

        public static readonly DependencyProperty AudioPlaceholderFileProperty =
            DependencyProperty.Register(
                nameof(AudioPlaceholderFile),
                typeof(string),
                typeof(ResourceViewerControl),
                new PropertyMetadata(null, OnPlaceholderFileChanged));

        public string? VideoPlaceholderFile
        {
            get => (string?)GetValue(VideoPlaceholderFileProperty);
            set => SetValue(VideoPlaceholderFileProperty, value);
        }

        public static readonly DependencyProperty VideoPlaceholderFileProperty =
            DependencyProperty.Register(
                nameof(VideoPlaceholderFile),
                typeof(string),
                typeof(ResourceViewerControl),
                new PropertyMetadata(null, OnPlaceholderFileChanged));

        private static void OnRootFolderChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ResourceViewerControl ctrl)
                ctrl.RefreshView();
        }

        private static void OnPlaceholderFileChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ResourceViewerControl ctrl)
                ctrl.RefreshView();
        }

        private void ResourceViewerControl_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.OldValue is INotifyPropertyChanged oldNpc)
                oldNpc.PropertyChanged -= Step_PropertyChanged;

            if (e.NewValue is INotifyPropertyChanged newNpc)
                newNpc.PropertyChanged += Step_PropertyChanged;

            RefreshView();
        }

        private void Step_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(QuestionStepResource.ResourceFileName) ||
                e.PropertyName == nameof(QuestionStepResource.ResourceTyp))
            {
                RefreshView();
            }
        }

        public override void RefreshView()
        {
            SetMasterVisibility();

            if (DataContext is not QuestionStepResource step)
            {
                ResetView();
                _currentFullPath = null;
                _lastRefreshKey = null;
                return;
            }

            var refreshKey = $"{RootFolder}|{step.ResourceTyp}|{step.ResourceFileName}|{AudioPlaceholderFile}|{VideoPlaceholderFile}|{IsMasterView}|{step.Ausschnitt}";
            if (_lastRefreshKey == refreshKey)
                return;

            _lastRefreshKey = refreshKey;

            ResetView();
            _currentFullPath = null;

            if (string.IsNullOrWhiteSpace(step.ResourceFileName))
                return;

            if (string.IsNullOrWhiteSpace(RootFolder))
                return;

            var fullPath = Path.Combine(RootFolder, step.ResourceFileName);
            if (!File.Exists(fullPath))
                return;

            _currentFullPath = fullPath;
            spieler.Lade(step.Ausschnitt);

            switch (step.ResourceTyp)
            {
                case ResourceType.Image:
                    ShowImage(fullPath);
                    break;

                case ResourceType.Audio:
                    ShowAudio(fullPath);
                    break;

                case ResourceType.Video:
                    ShowVideo(fullPath);
                    break;

                case ResourceType.Document:
                    ShowDocument();
                    break;
            }
        }

        private void ResetView()
        {
            ImgPreview.Source = null;
            ImgPreview.Visibility = Visibility.Collapsed;
            ImageContainer.Visibility = Visibility.Collapsed;

            ZeigePlatzhalter(null);

            MediaHinweis.Text = string.Empty;
            MediaHinweis.Visibility = Visibility.Collapsed;

            try
            {
                spieler.Entlade();
            }
            catch
            {
            }

            MediaPlayer.Source = null;
            MediaPlayer.Visibility = Visibility.Collapsed;
            ZeigeMedienkarte(video: false);

            MediaPlayerBorder.Visibility = Visibility.Collapsed;
            MediaContainer.Visibility = Visibility.Collapsed;

            DocumentContainer.Visibility = Visibility.Collapsed;
        }

        private void SetMasterVisibility()
        {
            MediaDesignation.Visibility = IsMasterView
                ? Visibility.Visible
                : Visibility.Collapsed;

            MediaControls.Visibility = IsMasterView
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private void ShowImage(string fullPath)
        {
            if (Bilder.Hole(fullPath) is not { } image)
            {
                ZeigeHinweis($"Dieses Bild lässt sich nicht anzeigen: {Path.GetFileName(fullPath)}");
                return;
            }

            ImgPreview.Source = image;
            ImgPreview.Visibility = Visibility.Visible;
            ImageContainer.Visibility = Visibility.Visible;
        }

        /// <summary>Zeigt statt des Mediums einen lesbaren Satz.</summary>
        private void ZeigeHinweis(string text)
        {
            MediaHinweis.Text = text;
            MediaHinweis.Visibility = Visibility.Visible;
        }

        /// <summary>
        /// Der Ton wird erst beim Abspielen geöffnet. Beim Lied steht dieselbe Datei in vielen Ansichten zugleich (jede Stufe, laufend,
        /// als Nächstes, am Beamer), und ein vorab geöffnetes <c>MediaElement</c> spielt sie an: gemessen 27 Spieler beim Öffnen der
        /// Frage und rund zehn je Stufe.
        /// </summary>
        private void ShowAudio(string fullPath)
        {
            MediaPlayer.Source = new Uri(fullPath, UriKind.Absolute);
            ZeigeMedienkarte(video: false);
            ZeigePlatzhalter(AudioPlaceholderFile);
            MediaPlayerBorder.Visibility = Visibility.Visible;
            MediaContainer.Visibility = Visibility.Visible;
        }

        private void ShowVideo(string fullPath)
        {
            MediaPlayer.Source = new Uri(fullPath, UriKind.Absolute);
            spieler.OeffneVorab();
            ZeigeMedienkarte(video: true);
            ZeigePlatzhalter(VideoPlaceholderFile);
            MediaPlayerBorder.Visibility = Visibility.Visible;
            MediaContainer.Visibility = Visibility.Visible;
        }

        /// <summary>
        /// Ein Medium, das sich nicht abspielen lässt, sagt es - statt als schwarze, stumme
        /// Fläche dazustehen.
        /// <para>
        /// <b>Es gab im ganzen Projekt keinen einzigen <c>MediaFailed</c>-Behandler</b>
        /// (2026-09-07 nachgemessen). <c>MediaElement</c> wirft dabei nicht: das Ereignis läuft
        /// die Baumhierarchie hoch, und wenn es niemand nimmt, geschieht <b>nichts</b>. Der
        /// Spielleiter drückt „Abspielen", es passiert nichts, und niemand erfährt warum. Genau
        /// so verhält sich ein <c>.webm</c> ohne die Windows-Erweiterung.
        /// </para>
        /// <para>
        /// Derselbe Weg wie beim unlesbaren Bild: die Fläche verschwindet, der Satz erscheint.
        /// Ein Fehlerfenster mit Stapelspur wäre mitten im Abend das Gegenteil von Hilfe.
        /// </para>
        /// </summary>
        private void MediaPlayer_MediaFailed(object sender, ExceptionRoutedEventArgs e)
        {
            // Am Beamer bleibt die Karte stehen: der Satz ist fuer den Spielleiter, und bei ihm steht er auch.
            if (!IsMasterView)
            {
                Zeige(laeuft: false);
                return;
            }

            MediaPreviewCoordinator.UnsignStartedMedia(this);

            var name = MediaPlayer.Source == null
                ? "Die Datei"
                : Path.GetFileName(MediaPlayer.Source.LocalPath);

            MediaPlayerBorder.Visibility = Visibility.Collapsed;
            MediaControls.Visibility = Visibility.Collapsed;
            MediaContainer.Visibility = Visibility.Visible;

            ZeigeHinweis($"Dieses Medium lässt sich nicht abspielen: {name}");
        }

        private void ShowDocument()
        {
            DocumentContainer.Visibility = Visibility.Visible;
        }

        private void Start_Click(object sender, RoutedEventArgs e)
        {
            MediaPreviewCoordinator.RegisterStartedMedia(this);
            spieler.Starte();
        }

        private void Stop_Click(object sender, RoutedEventArgs e)
        {
            spieler.Halte();
            MediaPreviewCoordinator.UnsignStartedMedia(this);
        }

        private void Preview_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (DataContext is not QuestionStepResource step)
                return;

            if (step.ResourceTyp != ResourceType.Image && step.ResourceTyp != ResourceType.Video)
                return;

            if (string.IsNullOrWhiteSpace(_currentFullPath) || !File.Exists(_currentFullPath))
                return;

            MediaPreviewCoordinator.ShowOnAll(_currentFullPath, step.ResourceTyp, step.Ausschnitt);
        }
    }
}