using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace Clawd;

/// <summary>Puts the user's window into a part of its monitor's work area (Windows only, like the Win11 Snap Layouts but with our own cells).</summary>
[SupportedOSPlatform("windows")]
static class WindowSnap
{
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int cbSize; public RECT Monitor, Work; public uint Flags; }

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder sb, int n);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr mon, ref MONITORINFO mi);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT r, int size);

    /// <summary>The active window if it is a normal application window (not ours, not the desktop or the taskbar), else IntPtr.Zero.</summary>
    public static IntPtr TargetNow()
    {
        var h = GetForegroundWindow();
        if (h == IntPtr.Zero || !IsWindowVisible(h)) return IntPtr.Zero;
        GetWindowThreadProcessId(h, out var pid);
        if (pid == Environment.ProcessId) return IntPtr.Zero;
        var sb = new StringBuilder(64);
        GetClassName(h, sb, 64);
        return sb.ToString() is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Progman" or "WorkerW" ? IntPtr.Zero : h;
    }

    /// <summary>fx, fy, fw, fh: the target cell as parts (0..1) of the monitor's work area. false = nothing happened (no window, or it belongs to an elevated program).</summary>
    public static bool Apply(IntPtr h, double fx, double fy, double fw, double fh, bool maximize)
    {
        if (h == IntPtr.Zero) return false;
        if (maximize) return ShowWindow(h, 3);   // SW_MAXIMIZE
        if (IsZoomed(h)) ShowWindow(h, 9);       // SW_RESTORE

        var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(MonitorFromWindow(h, 2), ref mi)) return false;   // MONITOR_DEFAULTTONEAREST
        int ww = mi.Work.R - mi.Work.L, wh = mi.Work.B - mi.Work.T;
        int x = mi.Work.L + (int)Math.Round(ww * fx), y = mi.Work.T + (int)Math.Round(wh * fy);
        int w = (int)Math.Round(ww * fw), hh = (int)Math.Round(wh * fh);

        // Win10/11 windows have invisible resize borders: the visible frame is smaller than the window rectangle
        int dl = 0, dt = 0, dr = 0, db = 0;
        if (GetWindowRect(h, out var r) && DwmGetWindowAttribute(h, 9, out var f, Marshal.SizeOf<RECT>()) == 0)   // DWMWA_EXTENDED_FRAME_BOUNDS
        { dl = f.L - r.L; dt = f.T - r.T; dr = r.R - f.R; db = r.B - f.B; }

        return SetWindowPos(h, IntPtr.Zero, x - dl, y - dt, w + dl + dr, hh + dt + db, 0x0004 | 0x0010);   // NOZORDER | NOACTIVATE
    }
}
