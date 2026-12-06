using System.Runtime.InteropServices;

namespace Clawd;

/// <summary>Linux (X11 / XWayland) helpers: click-through windows, global cursor, idle time. Every call is safe: if a library is missing, it quietly does nothing.</summary>
static class X11
{
    [DllImport("libX11.so.6")] static extern IntPtr XOpenDisplay(IntPtr name);
    [DllImport("libX11.so.6")] static extern int XFlush(IntPtr d);
    [DllImport("libX11.so.6")] static extern int XCloseDisplay(IntPtr d);
    [DllImport("libX11.so.6")] static extern IntPtr XDefaultRootWindow(IntPtr d);
    [DllImport("libX11.so.6")] static extern int XFree(IntPtr p);
    [DllImport("libX11.so.6")] static extern int XQueryPointer(IntPtr d, IntPtr w, out IntPtr root, out IntPtr child, out int rx, out int ry, out int wx, out int wy, out uint mask);
    [DllImport("libXext.so.6")] static extern void XShapeCombineRectangles(IntPtr d, IntPtr w, int kind, int x, int y, IntPtr rects, int n, int op, int ordering);
    [DllImport("libXext.so.6")] static extern void XShapeCombineMask(IntPtr d, IntPtr w, int kind, int x, int y, IntPtr mask, int op);
    [DllImport("libXss.so.1")] static extern IntPtr XScreenSaverAllocInfo();
    [DllImport("libXss.so.1")] static extern int XScreenSaverQueryInfo(IntPtr d, IntPtr drawable, IntPtr info);

    static IntPtr dpy;
    static bool failed;

    static long failedAt;
    static void Fail(Exception? e = null) { failed = true; failedAt = Environment.TickCount64; if (e != null) Diag.Warn(e); }

    static bool Open()
    {
        if (failed && Environment.TickCount64 - failedAt > 60_000) { failed = false; if (dpy != IntPtr.Zero) { try { XCloseDisplay(dpy); } catch (Exception ex0) { Diag.Warn(ex0); } } dpy = IntPtr.Zero; }   // try again after a minute
        if (failed) return false;
        if (dpy == IntPtr.Zero) dpy = XOpenDisplay(IntPtr.Zero);
        if (dpy == IntPtr.Zero) Fail();
        return !failed;
    }

    /// <summary>Mouse clicks fall through the window (empty input shape). off = back to the normal shape.</summary>
    public static void ClickThrough(IntPtr xid, bool on)
    {
        if (xid == IntPtr.Zero) return;
        try
        {
            if (!Open()) return;
            const int ShapeInput = 2, ShapeSet = 0;
            if (on) XShapeCombineRectangles(dpy, xid, ShapeInput, 0, 0, IntPtr.Zero, 0, ShapeSet, 0);
            else XShapeCombineMask(dpy, xid, ShapeInput, 0, 0, IntPtr.Zero, ShapeSet);
            XFlush(dpy);
        }
        catch (Exception e) { Fail(e); }
    }

    public static bool TryGetCursor(out int x, out int y)
    {
        x = y = 0;
        try
        {
            if (!Open()) return false;
            if (XQueryPointer(dpy, XDefaultRootWindow(dpy), out _, out _, out x, out y, out _, out _, out _) == 0) return false;
            return true;
        }
        catch (Exception e) { Fail(e); return false; }
    }

    static bool noXss;

    [StructLayout(LayoutKind.Sequential)]
    struct XScreenSaverInfo { public UIntPtr window; public int state, kind; public UIntPtr til_or_since, idle, eventMask; }

    /// <summary>Seconds since the last keyboard / mouse input (needs libXss; otherwise 0 = "always active").</summary>
    public static double IdleSeconds()
    {
        if (noXss) return 0;
        try
        {
            if (!Open()) return 0;
            var info = XScreenSaverAllocInfo();
            if (info == IntPtr.Zero) return 0;
            try
            {
                if (XScreenSaverQueryInfo(dpy, XDefaultRootWindow(dpy), info) == 0) return 0;
                var xs = Marshal.PtrToStructure<XScreenSaverInfo>(info);
                return (ulong)xs.idle / 1000.0;   // idle time in ms
            }
            finally { XFree(info); }
        }
        catch (Exception e) { noXss = true; Diag.Warn(e); return 0; }
    }
}
