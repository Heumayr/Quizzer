using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Quizzer.Base
{
    /// <summary>
    /// Findet den Bildschirm für die Spieleransicht und legt das Fenster dorthin (M82). Alle Maße in Bildpunkten, wie Windows sie
    /// meldet und annimmt: so spielt es keine Rolle, ob Laptop und Beamer verschieden skaliert sind.
    /// </summary>
    internal static class Beamerplatz
    {
        /// <summary>Alle Bildschirme; ein Test setzt eine Attrappe.</summary>
        internal static Func<IReadOnlyList<Int32Rect>> Bildschirme { get; set; } = LiesBildschirme;

        /// <summary>Der Bildschirm unter einem Fenster; ein Test setzt eine Attrappe.</summary>
        internal static Func<Window, Int32Rect> BildschirmVon { get; set; } = LiesBildschirmVon;

        internal static void Reset()
        {
            Bildschirme = LiesBildschirme;
            BildschirmVon = LiesBildschirmVon;
        }

        /// <summary>
        /// Wohin die Spieleransicht gehört: auf einen anderen Bildschirm als die Spielleitung. <c>null</c> heißt, sie bleibt, wo sie
        /// ist - es gibt nur einen, oder sie steht schon richtig.
        /// </summary>
        internal static Int32Rect? Waehle(IReadOnlyList<Int32Rect> alle, Int32Rect spielleitung, Int32Rect? jetzt)
        {
            if (jetzt is { } platz && platz != spielleitung && alle.Contains(platz))
                return null;

            var andere = alle.Where(b => b != spielleitung).ToList();

            return andere.Count == 0 ? null : andere[0];
        }

        /// <summary>Legt das Fenster mitten auf den Bildschirm. Danach füllt Vollbild genau diesen.</summary>
        internal static void Lege(Window fenster, Int32Rect bildschirm)
        {
            var handle = new WindowInteropHelper(fenster).Handle;

            if (handle == IntPtr.Zero)
                return;

            const uint ohneReihenfolgeUndFokus = 0x0004 | 0x0010;
            SetWindowPos(handle, IntPtr.Zero,
                bildschirm.X + bildschirm.Width / 8, bildschirm.Y + bildschirm.Height / 8,
                bildschirm.Width * 3 / 4, bildschirm.Height * 3 / 4,
                ohneReihenfolgeUndFokus);
        }

        private static IReadOnlyList<Int32Rect> LiesBildschirme()
        {
            var gefunden = new List<Int32Rect>();

            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (_, _, ref rahmen, _) =>
            {
                gefunden.Add(rahmen.AlsInt32Rect());
                return true;
            }, IntPtr.Zero);

            return gefunden;
        }

        private static Int32Rect LiesBildschirmVon(Window fenster)
        {
            const int naechster = 2;
            var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            var monitor = MonitorFromWindow(new WindowInteropHelper(fenster).Handle, naechster);

            return monitor != IntPtr.Zero && GetMonitorInfo(monitor, ref info) ? info.rcMonitor.AlsInt32Rect() : Int32Rect.Empty;
        }

        private delegate bool MonitorEnumProc(IntPtr monitor, IntPtr hdc, ref RECT rahmen, IntPtr daten);

        [DllImport("user32.dll")]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr ausschnitt, MonitorEnumProc rueckruf, IntPtr daten);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, int dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int left;
            public int top;
            public int right;
            public int bottom;

            public readonly Int32Rect AlsInt32Rect() => new(left, top, right - left, bottom - top);
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public int dwFlags;
        }
    }
}
