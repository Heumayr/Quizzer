using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Quizzer.Base.Zoom
{
    /// <summary>Der Bildschirm unter einem Fenster - ganze Fläche und die ohne Taskleiste.</summary>
    internal static class Bildschirm
    {
        private const int MonitorDefaultToNearest = 0x00000002;

        /// <summary>Die Fläche ohne Taskleiste in WPF-Einheiten. Ohne Fensterhandle die des Hauptbildschirms.</summary>
        internal static Rect Arbeitsflaeche(Window fenster)
        {
            var handle = new WindowInteropHelper(fenster).Handle;

            if (handle == IntPtr.Zero || !Lies(handle, out var info))
                return SystemParameters.WorkArea;

            var dpi = VisualTreeHelper.GetDpi(fenster);
            var r = info.rcWork;

            return new Rect(r.left / dpi.DpiScaleX, r.top / dpi.DpiScaleY,
                (r.right - r.left) / dpi.DpiScaleX, (r.bottom - r.top) / dpi.DpiScaleY);
        }

        /// <summary>Beantwortet WM_GETMINMAXINFO mit dem ganzen Bildschirm statt der Arbeitsfläche - das Fenster deckt die Taskleiste zu.</summary>
        internal static void MaximiereUeberTaskleiste(IntPtr hwnd, IntPtr lParam)
        {
            var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);

            if (Lies(hwnd, out var info))
            {
                mmi.ptMaxPosition.x = 0;
                mmi.ptMaxPosition.y = 0;
                mmi.ptMaxSize.x = info.rcMonitor.right - info.rcMonitor.left;
                mmi.ptMaxSize.y = info.rcMonitor.bottom - info.rcMonitor.top;
                mmi.ptMaxTrackSize = mmi.ptMaxSize;
            }

            Marshal.StructureToPtr(mmi, lParam, true);
        }

        private static bool Lies(IntPtr hwnd, out MONITORINFO info)
        {
            info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            var monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);

            return monitor != IntPtr.Zero && GetMonitorInfo(monitor, ref info);
        }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, int dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int x;
            public int y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MINMAXINFO
        {
            public POINT ptReserved;
            public POINT ptMaxSize;
            public POINT ptMaxPosition;
            public POINT ptMinTrackSize;
            public POINT ptMaxTrackSize;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public int dwFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int left;
            public int top;
            public int right;
            public int bottom;
        }
    }
}
