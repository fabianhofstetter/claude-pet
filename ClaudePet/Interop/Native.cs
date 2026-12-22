using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace ClaudePet.Interop;

/// <summary>Ein Monitor in echten Bildschirm-Pixeln: Arbeitsbereich ohne Taskleiste und Skalierung (1.5 = 150 %).</summary>
public sealed record MonitorInfo(string Name, System.Drawing.Rectangle Work, double Scale);

internal static class Native
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const uint SWP_NOSIZE = 0x0001, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010;
    private const uint MONITOR_DEFAULTTONEAREST = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; }

    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(POINT pt, uint flags);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr hMonitor, int dpiType, out uint dpiX, out uint dpiY);

    /// <summary>Nicht in Alt+Tab anzeigen und beim Anklicken keinen Fokus klauen.</summary>
    public static void MakeToolWindow(Window w)
    {
        var hwnd = new WindowInteropHelper(w).Handle;
        int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
        SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
    }

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    /// <summary>Eckiges Fenster ohne Windows-Rand (Windows 11); auf älteren Windows-Versionen ohne Wirkung.</summary>
    public static void SquareFrame(Window w)
    {
        var hwnd = new WindowInteropHelper(w).Handle;
        int doNotRound = 1, none = unchecked((int)0xFFFFFFFE);
        DwmSetWindowAttribute(hwnd, 33, ref doNotRound, 4); // DWMWA_WINDOW_CORNER_PREFERENCE
        DwmSetWindowAttribute(hwnd, 34, ref none, 4);       // DWMWA_BORDER_COLOR = keiner
    }

    /// <summary>Mausposition in echten Bildschirm-Pixeln.</summary>
    public static System.Drawing.Point CursorPx()
    {
        GetCursorPos(out var p);
        return new System.Drawing.Point(p.X, p.Y);
    }

    private static MonitorInfo Of(System.Windows.Forms.Screen s)
    {
        var center = new POINT { X = s.Bounds.Left + s.Bounds.Width / 2, Y = s.Bounds.Top + s.Bounds.Height / 2 };
        double scale = 1;
        if (GetDpiForMonitor(MonitorFromPoint(center, MONITOR_DEFAULTTONEAREST), 0, out var dpi, out _) == 0 && dpi > 0)
            scale = dpi / 96.0;
        return new MonitorInfo(s.DeviceName, s.WorkingArea, scale);
    }

    public static MonitorInfo Primary() => Of(System.Windows.Forms.Screen.PrimaryScreen ?? System.Windows.Forms.Screen.AllScreens[0]);

    public static MonitorInfo MonitorAt(System.Drawing.Point px) => Of(System.Windows.Forms.Screen.FromPoint(px));

    public static List<MonitorInfo> Monitors() => System.Windows.Forms.Screen.AllScreens.Select(Of).ToList();

    /// <summary>Der gespeicherte Monitor, falls er noch angeschlossen ist.</summary>
    public static MonitorInfo? MonitorByName(string? name) =>
        string.IsNullOrEmpty(name) ? null : Monitors().FirstOrDefault(m => m.Name == name);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT r);

    /// <summary>Setzt Ecke und Größe in echten Pixeln; false, wenn das Fenster schon genau so liegt.</summary>
    public static bool MoveAndResize(IntPtr hwnd, int x, int y, int w, int h)
    {
        GetWindowRect(hwnd, out var r);
        if (r.Left == x && r.Top == y && r.Right - r.Left == w && r.Bottom - r.Top == h) return false;
        SetWindowPos(hwnd, IntPtr.Zero, x, y, w, h, SWP_NOZORDER | SWP_NOACTIVATE);
        return true;
    }

    /// <summary>Setzt die linke obere Ecke des Fensters in echten Pixeln; die Größe bleibt.</summary>
    public static void MoveTo(IntPtr hwnd, int x, int y) =>
        SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);

    /// <summary>Schiebt ein gewachsenes Fenster so weit hoch, dass sein unterer Rand im Bild bleibt.</summary>
    public static void KeepInWorkArea(Window w)
    {
        var hwnd = new WindowInteropHelper(w).Handle;
        if (hwnd == IntPtr.Zero || !GetWindowRect(hwnd, out var r)) return;
        var work = MonitorAt(new System.Drawing.Point((r.Left + r.Right) / 2, r.Top)).Work;
        if (r.Bottom > work.Bottom) MoveTo(hwnd, r.Left, Math.Max(work.Top, work.Bottom - (r.Bottom - r.Top)));
    }

    /// <summary>
    /// Öffnet ein Fenster mittig auf dem Arbeitsbereich dieses Monitors. Erst wird es dorthin gelegt, dann gezeigt:
    /// so entsteht es gleich mit der Skalierung dieses Monitors und springt nicht von einem zum anderen.
    /// </summary>
    public static void ShowCentered(Window w, MonitorInfo m)
    {
        w.WindowStartupLocation = WindowStartupLocation.Manual;
        w.MaxHeight = m.Work.Height / m.Scale; // nie höher als die Arbeitsfläche: sonst sind die unteren Knöpfe nicht erreichbar
        var hwnd = new WindowInteropHelper(w).EnsureHandle();
        MoveTo(hwnd, m.Work.Left, m.Work.Top);
        w.Loaded += (_, _) =>
        {
            double s = VisualTreeHelper.GetDpi(w).DpiScaleX;
            int cw = (int)Math.Round(w.ActualWidth * s), ch = (int)Math.Round(w.ActualHeight * s);
            MoveTo(hwnd, m.Work.Left + Math.Max(0, (m.Work.Width - cw) / 2), m.Work.Top + Math.Max(0, (m.Work.Height - ch) / 2));
        };
        w.Show();
    }
}
