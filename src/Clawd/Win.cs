using System.Runtime.InteropServices;
using Avalonia;

namespace Clawd;

/// <summary>Windows helpers: taskbar rect, keep-on-top, hide from Alt+Tab. On Linux the cursor, idle time and click-through go through X11.cs; the rest are no-ops.</summary>
static class Win
{
    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowW(string cls, string? title);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int idx);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int idx, int val);

    [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO p);

    /// <summary>Seconds since the last keyboard / mouse input anywhere in Windows.</summary>
    public static double IdleSeconds()
    {
        if (OperatingSystem.IsLinux()) return X11.IdleSeconds();
        if (!OperatingSystem.IsWindows()) return 0;
        var i = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
        if (!GetLastInputInfo(ref i)) return 0;
        return unchecked((uint)Environment.TickCount - i.dwTime) / 1000.0;
    }

    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);

    public static bool TryGetCursor(out int x, out int y)
    {
        x = y = 0;
        if (OperatingSystem.IsLinux()) return X11.TryGetCursor(out x, out y);
        if (!OperatingSystem.IsWindows() || !GetCursorPos(out var p)) return false;
        x = p.X; y = p.Y;
        return true;
    }

    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);

    public static bool IsAltDown() => OperatingSystem.IsWindows() && (GetAsyncKeyState(0x12) & 0x8000) != 0;

    /// <summary>WS_EX_TRANSPARENT | WS_EX_LAYERED: mouse clicks fall through the window to whatever is below.</summary>
    public static void SetClickThrough(IntPtr hwnd, bool on)
    {
        if (OperatingSystem.IsLinux()) { X11.ClickThrough(hwnd, on); return; }
        if (!OperatingSystem.IsWindows() || hwnd == IntPtr.Zero) return;
        int ex = GetWindowLong(hwnd, -20);
        int want = on ? ex | 0x20 | 0x80000 : ex & ~0x20;
        if (want != ex) SetWindowLong(hwnd, -20, want);
    }

    public static bool TryGetTaskbar(out PixelRect r)
    {
        r = default;
        if (!OperatingSystem.IsWindows()) return false;
        var h = FindWindowW("Shell_TrayWnd", null);
        if (h == IntPtr.Zero || !GetWindowRect(h, out var q)) return false;
        r = new PixelRect(q.Left, q.Top, q.Right - q.Left, q.Bottom - q.Top);
        return true;
    }

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, System.Text.StringBuilder sb, int max);

    // Windows' own flyouts that must never be covered by us: the tray's "^" overflow, Start, search, quick settings, widgets...
    static readonly HashSet<string> FlyoutClasses = new()
    {
        "TopLevelWindowForOverflowXamlIsland",   // Windows 11: the tray overflow ("^")
        "NotifyIconOverflowWindow",              // Windows 10 / early Windows 11: the same
        "Windows.UI.Core.CoreWindow",            // Start, search, quick settings, calendar, widgets
        "XamlExplorerHostIslandWindow",
        "Shell_InputSwitchTopLevelWindow",       // language switcher
    };
    static DateTime flyoutChecked;
    static bool flyoutOpen;
    static IntPtr flyoutWnd;
    static string lastClass = "";
    static readonly System.Text.StringBuilder ClassSb = new(128);

    /// <summary>
    /// True while one of Windows' own flyouts has the focus. We are topmost and raise ourselves every second, which used to put
    /// the garland and the transparent windows OVER the tray's "^" menu so it could not be used. Set CLAWD_DEBUG_FG=1 to log the
    /// class of the focused window to %LOCALAPPDATA%\Clawd\fg.log (to add a flyout that is still missing from the list).
    /// </summary>
    static bool ShellFlyoutOpen()
    {
        var now = DateTime.UtcNow;
        if ((now - flyoutChecked).TotalMilliseconds < 100) return flyoutOpen;
        flyoutChecked = now;
        flyoutWnd = GetForegroundWindow();
        ClassSb.Clear();
        string cls = flyoutWnd != IntPtr.Zero && GetClassNameW(flyoutWnd, ClassSb, ClassSb.Capacity) > 0 ? ClassSb.ToString() : "";
        flyoutOpen = FlyoutClasses.Contains(cls);
        if (cls != lastClass)
        {
            lastClass = cls;
            if (Environment.GetEnvironmentVariable("CLAWD_DEBUG_FG") == "1")
                try
                {
                    var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Clawd");
                    Directory.CreateDirectory(dir);
                    File.AppendAllText(Path.Combine(dir, "fg.log"), $"{DateTime.Now:HH:mm:ss}  {cls}{(flyoutOpen ? "   <- flyout" : "")}\n");
                }
                catch (Exception ex0) { Diag.Warn(ex0); }
        }
        return flyoutOpen;
    }

    /// <summary>For windows that are raised only once (the garland): while a Windows flyout is open, stay below it. Returns true while yielding.</summary>
    public static bool YieldToFlyout(IntPtr hwnd)
    {
        if (!OperatingSystem.IsWindows() || hwnd == IntPtr.Zero || !ShellFlyoutOpen()) return false;
        SetWindowPos(hwnd, flyoutWnd, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        return true;
    }

    // The taskbar is topmost too, so we re-raise ourselves periodically.
    public static void Raise(IntPtr hwnd)
    {
        if (!OperatingSystem.IsWindows() || hwnd == IntPtr.Zero) return;
        if (ShellFlyoutOpen())
        {
            // a Windows flyout is open: sit right below it instead of covering it (NOSIZE | NOMOVE | NOACTIVATE)
            SetWindowPos(hwnd, flyoutWnd, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
            return;
        }
        // HWND_TOPMOST, NOSIZE | NOMOVE | NOACTIVATE | SHOWWINDOW
        SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 | 0x0040);
    }

    /// <summary>NOACTIVATE on: clicking the window does not steal the focus (the pet's windows); off: the window can take the keyboard (the opened island).</summary>
    public static void SetNoActivate(IntPtr hwnd, bool on)
    {
        if (!OperatingSystem.IsWindows() || hwnd == IntPtr.Zero) return;
        int ex = GetWindowLong(hwnd, -20);
        SetWindowLong(hwnd, -20, on ? ex | 0x08000000 : ex & ~0x08000000);
    }

    public static void MakeToolWindow(IntPtr hwnd)
    {
        if (!OperatingSystem.IsWindows() || hwnd == IntPtr.Zero) return;
        int ex = GetWindowLong(hwnd, -20);                       // GWL_EXSTYLE
        SetWindowLong(hwnd, -20, ex | 0x00000080 | 0x08000000);  // TOOLWINDOW | NOACTIVATE
    }
}
