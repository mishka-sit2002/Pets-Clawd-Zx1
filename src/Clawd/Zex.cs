using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace Clawd;

/// <summary>
/// Zex Bug junior - the Zx1 New Year mascot (a spider). A rare guest: drops down on a web, swings, hops onto the
/// screen edge, runs down it, runs along the taskbar to the middle, hops and waves. Triggers: app start (= PC start)
/// and right after the user took a new pet out of a box. Always click-through.
/// </summary>
static class Zex
{
    public static readonly bool AllYear = false;   // false: only Nov 29 - Jan 31. true: he may visit all year round
    public const double Chance = 0.3;              // chance per trigger
    public const double CooldownHours = 3;         // minimum pause between two visits
    public const double Total = 17.0;              // length of the whole visit, seconds

    public static bool Season(DateTime n) => AllYear || n.Month == 12 || n.Month == 1 || (n.Month == 11 && n.Day >= 29);

    // 12 columns, symmetric: 6 fuzzy legs, big round eyes (pupils look to the middle)
    static readonly string[] Rows =
    {
        "D..........D",
        ".D.DHDDHD.D.",
        "..DDDDDDDD..",
        "DDDWWDDWWDDD",
        "DDDWKDDKWDDD",
        "..DDDDDDDD..",
        ".D.DHDDHD.D.",
        "D..........D",
    };
    // same, without the top right leg: it is drawn separately while he waves
    public static readonly string[] WaveRows =
    {
        "D...........",
        ".D.DHDDHD...",
        "..DDDDDDDD..",
        "DDDWWDDWWDDD",
        "DDDWKDDKWDDD",
        "..DDDDDDDD..",
        ".D.DHDDHD.D.",
        "D..........D",
    };
    public static readonly Art Sprite = new("Zex Bug", "D=1F1F2B H=3B3B52", Rows);

    static string Marker => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Clawd", "zex_last");

    public static bool Cooling()
    {
        try
        {
            if (File.Exists(Marker) && long.TryParse(File.ReadAllText(Marker), out var ticks))
                return (DateTime.UtcNow - new DateTime(ticks, DateTimeKind.Utc)).TotalHours < CooldownHours;
        }
        catch (Exception ex0) { Diag.Warn(ex0); }
        return false;
    }

    public static void Stamp()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Marker)!);
            File.WriteAllText(Marker, DateTime.UtcNow.Ticks.ToString());
        }
        catch (Exception ex0) { Diag.Warn(ex0); }
    }
}

class ZexView : Control
{
    public double T = -1;     // seconds since the visit started; < 0 = nothing to draw
    public double Ground;     // y of the taskbar's top edge in view coordinates

    const double K = 4.2;     // size of one sprite cell
    // timeline
    const double Dropped = 2.4, Swung = 5.6, Landed = 6.2, Down = 7.9, Mid = 10.4, Hopped = 11.0, Waved = 15.2;

    static double Seg(double t, double a, double b) => Math.Clamp((t - a) / (b - a), 0, 1);
    static double Ease(double x) => x * x * (3 - 2 * x);
    static double Lerp(double a, double b, double t) => a + (b - a) * t;

    public override void Render(DrawingContext c)
    {
        if (T < 0) return;
        double t = T, W = Bounds.Width, g = Ground;
        double w = 12 * K, h = Zex.Sprite.Rows.Length * K;
        double ax = W * 0.22, L = g * 0.4;               // web anchor (top of the screen) and thread length
        double wallX = h / 2 + 2;                        // centre of the sprite while he clings to the left edge
        double x, y, rot = 0;
        bool wave = false;
        double thAmt = 1;                                // how much of the thread is still there
        double ex = ax, ey = L;                          // where the swing ends (jump-off point)
        {
            double th = -0.8;
            ex = ax + L * Math.Sin(th); ey = L * Math.Cos(th);
        }

        if (t < Dropped)                                  // 1) lowers himself on the web
        {
            x = ax; y = Lerp(-h, L, Ease(t / Dropped));
        }
        else if (t < Swung)                               // 2) swings, wider and wider
        {
            double tau = t - Dropped, amp = 0.12 + 0.68 * Ease(tau / (Swung - Dropped));
            double th = -amp * Math.Sin(2.454 * tau);
            x = ax + L * Math.Sin(th); y = L * Math.Cos(th); rot = -th;
        }
        else if (t < Landed)                              // 3) lets go and jumps onto the left screen edge
        {
            double u = Seg(t, Swung, Landed);
            x = Lerp(ex, wallX, u); y = Lerp(ey, ey + 30, u) - 25 * Math.Sin(Math.PI * u);
            rot = Lerp(0.8, Math.PI / 2, Ease(u));
            thAmt = 1 - u;
        }
        else if (t < Down)                                // 4) runs down the edge, then turns onto the taskbar
        {
            double u = Seg(t, Landed, Down), e = Ease(u);
            x = wallX; y = Lerp(ey + 30, g - w / 2 - 1, e); rot = Math.PI / 2 + Math.Sin(t * 22) * 0.05;
            double turn = Ease(Seg(u, 0.8, 1));
            if (turn > 0)
            {
                rot = Lerp(Math.PI / 2, 0, turn); y = Lerp(g - w / 2 - 1, g - h / 2, turn); x = Lerp(wallX, w / 2 + 4, turn);
            }
            thAmt = 0;
        }
        else if (t < Mid)                                 // 5) scuttles along the taskbar to the middle
        {
            double u = Ease(Seg(t, Down, Mid));
            x = Lerp(w / 2 + 4, W / 2, u); y = g - h / 2 - Math.Abs(Math.Sin(t * 13)) * 3; rot = Math.Sin(t * 26) * 0.06;
            thAmt = 0;
        }
        else if (t < Hopped)                              // 6) jumps in the middle
        {
            double u = Seg(t, Mid, Hopped);
            x = W / 2; y = g - h / 2 - 26 * Math.Sin(Math.PI * u);
            thAmt = 0;
        }
        else if (t < Waved)                               // 7) waves his paw and says hi
        {
            x = W / 2; y = g - h / 2; wave = true;
            thAmt = 0;
        }
        else                                              // 8) scuttles away to the right
        {
            double u = Ease(Seg(t, Waved, Zex.Total));
            x = Lerp(W / 2, W + 40, u); y = g - h / 2 - Math.Abs(Math.Sin(t * 13)) * 3; rot = Math.Sin(t * 26) * 0.06;
            thAmt = 0;
        }

        // the web: from the top of the screen to the top of his body
        if (thAmt > 0)
        {
            var top = new Point(x + Math.Sin(rot) * h / 2, y - Math.Cos(rot) * h / 2);
            var end = t >= Swung ? new Point(Lerp(top.X, ax, 1 - thAmt), Lerp(top.Y, 0, 1 - thAmt)) : top;
            using (c.PushOpacity(thAmt))
                c.DrawLine(new Pen(Px.B(235, 235, 245, 210), 1.2), new Point(ax, 0), end);
        }

        MascotArt.Map(c, Zex.Sprite, wave ? Zex.WaveRows : Zex.Sprite.Rows, x, y + h / 2, K, rot);

        if (wave)
        {
            // the paw: pivots on the right shoulder and swings up and down
            double px = x + 4 * K, py = y - h / 2 + 2.5 * K, a = -0.6 + 0.55 * Math.Sin(t * 10), len = 5 * K, th = 1.1 * K;
            using (c.PushTransform(Matrix.CreateTranslation(-px, -py) * Matrix.CreateRotation(a) * Matrix.CreateTranslation(px, py)))
            {
                Sprites.R(c, Zex.Sprite.Brush('D')!, px - 1, py - th / 2, len, th);
                Sprites.R(c, Zex.Sprite.Brush('H')!, px + len - K, py - th / 2, K, th);
            }
            if (t > Hopped + 0.4 && t < Waved - 0.4) Sprites.Bubble(c, x, y - h / 2 - 20, Loc.T("Привет! Я Зекс Баг-младший"));
        }
    }
}

/// <summary>Transparent click-through window over the screen (down to the taskbar) where Zex plays his visit.</summary>
class ZexWindow : Window
{
    readonly ZexView view = new();
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    DateTime last = DateTime.UtcNow, lastRaise = DateTime.MinValue;
    IntPtr hwnd = IntPtr.Zero;
    bool playing;

    public ZexWindow()
    {
        Content = view;
        Width = 800; Height = 600;
        CanResize = false;
        SystemDecorations = SystemDecorations.None;
        Background = Brushes.Transparent;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        timer.Tick += (_, _) => OnTick();
        timer.Start();

        World.OutingDone = () => After(3, () => Offer(false));   // the user has just taken a new pet
        After(25, () => Offer(false));                           // Clawd has just started (= the PC was just switched on)
    }

    static void After(double sec, Action a)
    {
        var tm = new DispatcherTimer { Interval = TimeSpan.FromSeconds(sec) };
        tm.Tick += (_, _) => { tm.Stop(); a(); };
        tm.Start();
    }

    void Offer(bool force)
    {
        if (playing) return;
        if (!force && (!Settings.D.Zex || !NY.InSeason(DateTime.Now) || Zex.Cooling() || Random.Shared.NextDouble() > Zex.Chance)) return;
        if (World.OutIdx >= 0 || !Geometry()) return;
        playing = true; view.T = 0; Zex.Stamp(); Activity.Add(Loc.T("Заходил Зекс Баг-младший"));
    }

    bool Geometry()
    {
        var scr = Screens.Primary;
        if (scr == null) return false;
        var b = scr.Bounds;
        double s = RenderScaling, groundPx;
        if (Win.TryGetTaskbar(out var tb) && tb.Width > tb.Height && tb.Y > b.Y + b.Height / 2) groundPx = tb.Y;
        else groundPx = scr.WorkingArea.Bottom;
        double h0 = (groundPx - b.Y) / s;
        view.Ground = h0 + 4;
        Width = b.Width / s; Height = h0 + 10;
        Position = new PixelPoint(b.X, b.Y);
        return true;
    }

    void OnTick()
    {
        var utc = DateTime.UtcNow;
        double dt = Math.Min((utc - last).TotalSeconds, 0.1);
        last = utc;
        if (!playing) { if (IsVisible) Hide(); return; }
        if (!IsVisible)
        {
            Show();
            hwnd = TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
            Win.MakeToolWindow(hwnd);
            Win.SetClickThrough(hwnd, true);   // never steals a click
            Geometry();
        }
        view.T += dt;
        if ((utc - lastRaise).TotalSeconds >= 1) { lastRaise = utc; Win.Raise(hwnd); }
        if (view.T >= Zex.Total) { playing = false; view.T = -1; Hide(); return; }
        view.InvalidateVisual();
    }
}
