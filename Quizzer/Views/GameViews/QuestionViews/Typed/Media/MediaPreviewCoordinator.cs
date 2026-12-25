using Quizzer.DataModels.Enumerations;
using Quizzer.DataModels.Questions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Windows;

namespace Quizzer.Views.GameViews.QuestionViews.Typed.Media
{
    public static class MediaPreviewCoordinator
    {
        public static object? StartedMedia { get; private set; }

        /// <summary>Welche Datei anläuft oder verstummt - der Beamer zeigt es mit (<c>ResourceViewerControl.Wiedergabe</c>).</summary>
        public static event Action<string, bool>? WiedergabeGeaendert;

        /// <summary>Die gerade laufende Datei, sonst <c>null</c>.</summary>
        public static string? LaufenderPfad => (StartedMedia as ResourceViewerControl)?.Pfad;

        private static void Melde(object? media, bool laeuft)
        {
            if (media is ResourceViewerControl { Pfad: { } pfad })
                WiedergabeGeaendert?.Invoke(pfad, laeuft);
        }

        public static void RegisterStartedMedia(object media)
        {
            if(StartedMedia != null)
            {
                StopRegisterdMedia();
                StartedMedia = null;
            }

            StartedMedia = media;
            Melde(media, true);
        }

        public static void UnsignStartedMedia(object media)
        {
            if (StartedMedia != media)
                return;

            StartedMedia = null;
            Melde(media, false);
        }

        public static void StopRegisterdMedia()
        {
            if (StartedMedia == null)
                return;

            if (StartedMedia is ResourceViewerControl rvc)
            {
                rvc.HalteWiedergabe();
            }

            Melde(StartedMedia, false);

            // Nachgemessen 2026-09-09: ResourceViewerControl ist der EINZIGE Anmelder im ganzen
            // Programm (RegisterStartedMedia hat genau eine Aufrufstelle). Hier stand ein TODO
            // fuer "andere Registrierungen" - es beschreibt keinen offenen Fall. Kaeme je eine
            // zweite Art hinzu, faellt sie hier durch und meldet sich nicht: dann gehoert an
            // diese Stelle ein Interface. Gehalten von MedienStoppUnitTests.

            StartedMedia = null;
        }


        public static bool FullScreenPreviewEnabled { get; set; } = false;

        private static readonly object SyncRoot = new();

        private static readonly List<Window> RegisteredOwners = new();
        private static readonly List<MediaPreviewWindow> ActiveWindows = new();

        private static bool isClosingGroup;
        private static Guid activeGroupId = Guid.Empty;

        public static void SetOwnerWindows(IEnumerable<Window> windows)
        {
            lock (SyncRoot)
            {
                RegisteredOwners.Clear();

                RegisteredOwners.AddRange(
                    windows
                        .Where(w => w != null)
                        .Distinct());
            }
        }

        public static void ClearOwnerWindows()
        {
            lock (SyncRoot)
            {
                RegisteredOwners.Clear();
            }
        }

        public static IReadOnlyList<Window> GetOwnerWindows()
        {
            lock (SyncRoot)
            {
                return RegisteredOwners.ToList();
            }
        }

        public static void Show(string filePath, ResourceType resourceType, int count = int.MaxValue)
        {
            lock (SyncRoot)
            {
                ShowInternal(RegisteredOwners, filePath, resourceType, count);
            }
        }

        public static void ShowOnAll(string filePath, ResourceType resourceType, Medienausschnitt ausschnitt = default)
        {
            lock (SyncRoot)
            {
                ShowInternal(RegisteredOwners, filePath, resourceType, RegisteredOwners.Count, ausschnitt);
            }
        }

        public static void ShowOnFirst(string filePath, ResourceType resourceType)
        {
            lock (SyncRoot)
            {
                ShowInternal(RegisteredOwners, filePath, resourceType, 1);
            }
        }

        public static void StartAll()
        {
            lock (SyncRoot)
            {
                foreach (var window in ActiveWindows.ToList())
                    window.StartPlayback();
            }
        }

        public static void StopAll()
        {
            lock (SyncRoot)
            {
                foreach (var window in ActiveWindows.ToList())
                    window.StopPlayback();
            }
        }

        public static void CloseAll()
        {
            lock (SyncRoot)
            {
                CloseAllInternal();
            }
        }

        private static void ShowInternal(
         IEnumerable<Window> owners,
         string filePath,
         ResourceType resourceType,
         int count,
         Medienausschnitt ausschnitt = default)
        {
            if (resourceType != ResourceType.Image && resourceType != ResourceType.Video)
                return;

            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return;

            var ownerList = owners
                .Where(w => w != null && w.IsLoaded)
                .Distinct()
                .Take(Math.Max(1, count))
                .ToList();

            if (ownerList.Count == 0)
                return;

            CloseAllInternal();
            activeGroupId = Guid.NewGuid();

            for (int i = 0; i < ownerList.Count; i++)
            {
                var owner = ownerList[i];
                bool isControlWindow = i == 0;

                var preview = new MediaPreviewWindow(
                    activeGroupId,
                    filePath,
                    resourceType,
                    isControlWindow)
                {
                    Ausschnitt = ausschnitt
                };

                preview.WindowStartupLocation = WindowStartupLocation.Manual;
                preview.WindowState = WindowState.Normal;
                preview.SizeToContent = SizeToContent.Manual;

                preview.Closed += Preview_Closed;
                ActiveWindows.Add(preview);

                preview.Show();

                // control window: respect taskbar
                // pure display windows: use full monitor
                ScreenHelper.MoveToMonitor(
                    preview,
                    owner,
                    useWorkArea: isControlWindow);

                preview.Dispatcher.BeginInvoke(new Action(() =>
                {
                    ScreenHelper.MoveToMonitor(
                        preview,
                        owner,
                        useWorkArea: isControlWindow);
                }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);

                preview.SetFullscreen(FullScreenPreviewEnabled);
            }
        }

        private static void Preview_Closed(object? sender, EventArgs e)
        {
            lock (SyncRoot)
            {
                if (isClosingGroup)
                    return;

                CloseAllInternal();
            }
        }

        private static void CloseAllInternal()
        {
            isClosingGroup = true;

            try
            {
                foreach (var window in ActiveWindows.ToList())
                {
                    window.Closed -= Preview_Closed;

                    if (window.IsLoaded)
                        window.Close();
                }

                ActiveWindows.Clear();
                activeGroupId = Guid.Empty;
            }
            finally
            {
                isClosingGroup = false;
            }
        }
    }
}