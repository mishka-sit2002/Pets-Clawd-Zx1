using System.Runtime.InteropServices;

namespace Clawd;

/// <summary>
/// Window layouts on Linux: X11 with an EWMH window manager (GNOME/Mutter, KDE/KWin, Xfce, Cinnamon, Openbox, ...).
/// On pure Wayland a program cannot move other programs' windows, so the module is not offered there.
/// </summary>
static class LinuxSnap
{
    [DllImport("libX11.so.6")] static extern IntPtr XOpenDisplay(IntPtr name);
    [DllImport("libX11.so.6")] static extern IntPtr XDefaultRootWindow(IntPtr d);
    [DllImport("libX11.so.6")] static extern IntPtr XInternAtom(IntPtr d, string name, bool onlyIfExists);
    [DllImport("libX11.so.6")] static extern int XGetWindowProperty(IntPtr d, IntPtr w, IntPtr prop, IntPtr offset, IntPtr length, bool delete, IntPtr reqType, out IntPtr actualType, out int actualFormat, out IntPtr nitems, out IntPtr bytesAfter, out IntPtr data);
    [DllImport("libX11.so.6")] static extern int XFree(IntPtr p);
    [DllImport("libX11.so.6")] static extern int XSendEvent(IntPtr d, IntPtr w, bool propagate, IntPtr mask, IntPtr ev);
    [DllImport("libX11.so.6")] static extern int XFlush(IntPtr d);
    [DllImport("libX11.so.6")] static extern bool XTranslateCoordinates(IntPtr d, IntPtr src, IntPtr dst, int x, int y, out int rx, out int ry, out IntPtr child);
    [DllImport("libX11.so.6")] static extern int XGetGeometry(IntPtr d, IntPtr w, out IntPtr root, out int x, out int y, out uint width, out uint height, out uint border, out uint depth);

    /// <summary>Set by the island: the work area (x, y, width, height in pixels, panels excluded) of the screen under a point.</summary>
    public static Func<int, int, (int X, int Y, int W, int H)?>? WorkAreaAt;

    static IntPtr dpy = IntPtr.Zero, root = IntPtr.Zero;
    static long failedAt;

    public static bool Supported =>
        OperatingSystem.IsLinux()
        && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY"))
        && !string.Equals(Environment.GetEnvironmentVariable("XDG_SESSION_TYPE"), "wayland", StringComparison.OrdinalIgnoreCase);

    static bool Open()
    {
        if (dpy != IntPtr.Zero) return true;
        if (failedAt != 0 && Environment.TickCount64 - failedAt < 60_000) return false;
        try { dpy = XOpenDisplay(IntPtr.Zero); if (dpy != IntPtr.Zero) { root = XDefaultRootWindow(dpy); failedAt = 0; } else failedAt = Environment.TickCount64; }
        catch (Exception ex0) { failedAt = Environment.TickCount64; Diag.Warn(ex0); }
        return dpy != IntPtr.Zero;
    }

    static IntPtr Atom(string name) => XInternAtom(dpy, name, false);

    /// <summary>A property made of 32-bit items (X stores them as C longs); null if it is missing.</summary>
    static long[]? Prop(IntPtr w, string name, long type, int maxItems)
    {
        if (XGetWindowProperty(dpy, w, Atom(name), IntPtr.Zero, new IntPtr(maxItems), false, new IntPtr(type), out _, out int fmt, out var n, out _, out var data) != 0 || data == IntPtr.Zero) return null;
        try
        {
            if (fmt != 32 || n == IntPtr.Zero) return null;
            var r = new long[(int)n];
            for (int i = 0; i < r.Length; i++) r[i] = Marshal.ReadIntPtr(data, i * IntPtr.Size).ToInt64();
            return r;
        }
        finally { XFree(data); }
    }

    /// <summary>The active window, unless it is ours, the desktop or a panel/dock. IntPtr.Zero = none.</summary>
    public static IntPtr TargetNow()
    {
        try
        {
            if (!Supported || !Open()) return IntPtr.Zero;
            var a = Prop(root, "_NET_ACTIVE_WINDOW", 33, 1);   // XA_WINDOW
            if (a == null || a.Length == 0 || a[0] == 0) return IntPtr.Zero;
            var w = new IntPtr(a[0]);
            var pid = Prop(w, "_NET_WM_PID", 6, 1);            // XA_CARDINAL
            if (pid != null && pid.Length > 0 && pid[0] == Environment.ProcessId) return IntPtr.Zero;
            var types = Prop(w, "_NET_WM_WINDOW_TYPE", 4, 8);   // XA_ATOM
            if (types != null)
            {
                long desktop = Atom("_NET_WM_WINDOW_TYPE_DESKTOP").ToInt64(), dock = Atom("_NET_WM_WINDOW_TYPE_DOCK").ToInt64();
                foreach (var t in types) if (t == desktop || t == dock) return IntPtr.Zero;
            }
            return w;
        }
        catch (Exception ex0) { Diag.Warn(ex0); return IntPtr.Zero; }
    }

    /// <summary>fx, fy, fw, fh: the cell as parts (0..1) of the work area of the window's screen.</summary>
    public static bool Apply(IntPtr w, double fx, double fy, double fw, double fh, bool maximize)
    {
        try
        {
            if (w == IntPtr.Zero || !Open()) return false;
            // a maximized window ignores moves: take the maximized state off first ("maximize" puts it on)
            Msg(w, "_NET_WM_STATE", maximize ? 1 : 0, Atom("_NET_WM_STATE_MAXIMIZED_VERT").ToInt64(), Atom("_NET_WM_STATE_MAXIMIZED_HORZ").ToInt64(), 1, 0);
            if (maximize) return true;

            XTranslateCoordinates(dpy, w, root, 0, 0, out int cx, out int cy, out _);
            XGetGeometry(dpy, w, out _, out _, out _, out uint cw, out uint ch, out _, out _);
            var area = WorkAreaAt?.Invoke(cx + (int)cw / 2, cy + (int)ch / 2);
            if (area == null) return false;
            var (ax, ay, aw, ah) = area.Value;

            // the frame (title bar, borders) lies outside the client area: the cell is meant for the whole frame
            int l = 0, r = 0, t = 0, b = 0;
            var ext = Prop(w, "_NET_FRAME_EXTENTS", 6, 4);   // left, right, top, bottom
            if (ext is { Length: 4 }) { l = (int)ext[0]; r = (int)ext[1]; t = (int)ext[2]; b = (int)ext[3]; }

            int x = ax + (int)Math.Round(aw * fx), y = ay + (int)Math.Round(ah * fy);
            int width = Math.Max(100, (int)Math.Round(aw * fw) - l - r), height = Math.Max(60, (int)Math.Round(ah * fh) - t - b);
            // _NET_MOVERESIZE_WINDOW: static gravity (10) = x, y are of the client area; x, y, width, height are all given; source = normal application
            Msg(w, "_NET_MOVERESIZE_WINDOW", 10 | (0xF << 8) | (1 << 12), x + l, y + t, width, height);
            return true;
        }
        catch (Exception ex0) { Diag.Warn(ex0); return false; }
    }

    /// <summary>A ClientMessage (format 32) to the root window, as window managers expect it. XEvent offsets are in units of the C long (4 or 8 bytes).</summary>
    static void Msg(IntPtr w, string type, long d0, long d1, long d2, long d3, long d4)
    {
        int p = IntPtr.Size;
        var ev = Marshal.AllocHGlobal(192);   // sizeof(XEvent) on 64-bit
        try
        {
            for (int i = 0; i < 192; i += 4) Marshal.WriteInt32(ev, i, 0);
            Marshal.WriteInt32(ev, 0, 33);               // ClientMessage
            Marshal.WriteInt32(ev, 2 * p, 1);            // send_event
            Marshal.WriteIntPtr(ev, 3 * p, dpy);
            Marshal.WriteIntPtr(ev, 4 * p, w);
            Marshal.WriteIntPtr(ev, 5 * p, Atom(type));
            Marshal.WriteInt32(ev, 6 * p, 32);           // format
            var d = new[] { d0, d1, d2, d3, d4 };
            for (int i = 0; i < 5; i++) Marshal.WriteIntPtr(ev, (7 + i) * p, new IntPtr(d[i]));
            XSendEvent(dpy, root, false, new IntPtr((1 << 20) | (1 << 19)), ev);   // SubstructureRedirect | SubstructureNotify
            XFlush(dpy);
        }
        finally { Marshal.FreeHGlobal(ev); }
    }
}
