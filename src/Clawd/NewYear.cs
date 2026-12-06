using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace Clawd;

/// <summary>New Year season helpers: poles + garland + ice patches on the taskbar, Santa hat with a bauble, "mom/dad" address.</summary>
static class NY
{
    public static bool InSeason(DateTime n) => Zex.Season(n);   // from Nov 29 to Jan 31
    public static bool On(DateTime n) => Settings.D.NewYear && InSeason(n);

    // ---- layout shared by the decor window (draws) and Clawd (slips): same inputs -> same poles ----
    public static List<double> Poles(double minX, double maxX, double s)
    {
        var l = new List<double>();
        for (double x = minX + 130 * s; x <= maxX - 60 * s; x += 240 * s) l.Add(x);
        return l;
    }

    /// <summary>Ice patches (screen px): the middle of every second span between two poles.</summary>
    public static List<(double l, double r)> Ice(double minX, double maxX, double s)
    {
        var p = Poles(minX, maxX, s);
        var res = new List<(double l, double r)>();
        for (int i = 1; i + 1 < p.Count; i += 2)
        {
            double m = (p[i] + p[i + 1]) / 2;
            res.Add((m - 55 * s, m + 55 * s));
        }
        return res;
    }

    public static bool OnIce(double x, double minX, double maxX, double s)
    {
        foreach (var (l, r) in Ice(minX, maxX, s)) if (x >= l && x <= r) return true;
        return false;
    }

    // ---- the one who lives next to Clawd: "папа" / "мама" (or nobody) ----
    static string owner = "-";   // m / f / -
    static string OwnerFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Clawd", "owner.txt");
    public static string? Addr => !Settings.D.AddressOwner ? null : owner == "m" ? Loc.T("папа") : owner == "f" ? Loc.T("мама") : null;
    public static bool OwnerSet => File.Exists(OwnerFile);

    /// <summary>Plain text without an address, or the "with address" text where {w} = папа/мама and {W} = Папа/Мама.</summary>
    public static string W(string plain, string withWho)
    {
        var a = Addr;
        if (string.IsNullOrEmpty(a)) return plain;
        return withWho.Replace("{w}", a).Replace("{W}", char.ToUpper(a[0]) + a.Substring(1));
    }

    public static string Pick(Random rnd)
    {
        string[] all = { Loc.T("Я тебя люблю, {w}!"), Loc.T("{W}, ты у меня самый лучший!"), Loc.T("{W}, а ты не устал?"), Loc.T("Скоро Новый год, {w}!"), Loc.T("{W}, давай наряжать ёлку!") };
        int n = On(DateTime.Now) ? all.Length : 3;
        return W(Loc.T("Я тебя люблю!"), all[rnd.Next(n)]);
    }

    // how many times he has already undressed / dressed: the first 10 times it goes badly
    static int dressN = -1;
    static string DressFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Clawd", "dress_count.txt");
    public static int NextDress()
    {
        if (dressN < 0) { try { dressN = int.Parse(File.ReadAllText(DressFile).Trim()); } catch { dressN = 0; } }
        int n = dressN++;
        try { Directory.CreateDirectory(Path.GetDirectoryName(DressFile)!); File.WriteAllText(DressFile, dressN.ToString()); } catch (Exception ex0) { Diag.Warn(ex0); }
        return n;
    }

    public static void Start()
    {
        try
        {
            if (File.Exists(OwnerFile)) { owner = File.ReadAllText(OwnerFile).Trim(); return; }
        }
        catch (Exception ex0) { Diag.Warn(ex0); }
        if (Wizard.Needed) return;               // the quick setup asks who he lives with
        if (!Settings.D.AddressOwner) return;   // switched off: he does not ask and does not use мама / папа
        // never asked yet (first launch, or the first launch after this update): ask a bit later, when the intro is over
        var tm = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        tm.Tick += (_, _) => { tm.Stop(); AskOwner(); };
        tm.Start();
    }

    public static void SetOwner(string v)
    {
        owner = v;
        try { Directory.CreateDirectory(Path.GetDirectoryName(OwnerFile)!); File.WriteAllText(OwnerFile, v); } catch (Exception ex0) { Diag.Warn(ex0); }
    }

    public static void AskOwner() => new WhoDialog(SetOwner).Show();

    public static bool Bauble = false;   // the golden bauble on the hat (off: the scarf is used instead)

    /// <summary>Red-and-white knitted scarf around the crab's body, one end hangs down the back. Same coordinates as Sprites.Crab.</summary>
    public static void Scarf(DrawingContext c, double x, double feetY, int dir, double squash, double size, double t)
    {
        const double P = Sprites.PX;
        var red = Px.B(205, 40, 50);
        var white = Px.B(248, 248, 248);
        using (c.PushTransform(Matrix.CreateScale(dir * size, squash * size) * Matrix.CreateTranslation(x, feetY)))
        {
            double ox = -6.5 * P, oy = -8 * P;
            for (int k = 2; k <= 10; k++)                                   // the band around the body
                Sprites.R(c, k % 2 == 0 ? red : white, ox + k * P, oy + 4 * P, P + 0.2, P * 1.3);
            double sway = Math.Sin(t * 4) * 1.2;
            for (int r = 0; r < 3; r++)                                     // the hanging end, striped, with a fringe
            {
                double sx = ox + 9 * P + (r == 2 ? sway : 0), sy = oy + (5.3 + r * 0.9) * P;
                Sprites.R(c, r % 2 == 0 ? white : red, sx, sy, 2 * P, P * 0.95);
            }
            Sprites.R(c, white, ox + 9 * P + sway, oy + 8 * P, P * 0.5, P * 0.6);
            Sprites.R(c, white, ox + 9.7 * P + sway, oy + 8 * P, P * 0.5, P * 0.6);
            Sprites.R(c, white, ox + 10.4 * P + sway, oy + 8 * P, P * 0.5, P * 0.6);
        }
    }

    // ---- Santa hat with a hanging bauble. x = head centre, top = top of the head, dir = where he looks ----
    public static void Hat(DrawingContext c, double x, double top, int dir, double t)
    {
        var red = Px.B(214, 40, 48);
        var dark = Px.B(160, 24, 34);
        var white = Px.B(250, 250, 250);
        double y = top + 3;
        int[] w = { 30, 26, 22, 18, 14, 10 };
        double lastX = x;
        for (int i = 0; i < w.Length; i++)
        {
            double lean = -dir * i * 2.2, rx = x - w[i] / 2.0 + lean, ry = y - 4 - (i + 1) * 4.5;
            Sprites.R(c, red, rx, ry, w[i], 4.7);
            Sprites.R(c, dark, dir > 0 ? rx : rx + w[i] - 4, ry, 4, 4.7);   // shaded side
            lastX = x + lean;
        }
        Sprites.R(c, white, x - 20, y - 5, 40, 7);                            // fur brim
        double tx = lastX - dir * 3, ty = y - 4 - w.Length * 4.5 + 2;
        c.DrawEllipse(white, null, new Point(tx, ty), 5, 5);                  // pompom
        if (!Bauble) return;
        // bauble on a thread, swaying
        double sw = Math.Sin(t * 2.2) * 2.5, bx = tx + sw, by = ty + 20;
        c.DrawLine(new Pen(Px.B(230, 230, 235), 1), new Point(tx, ty + 4), new Point(bx, by - 5));
        Sprites.R(c, Px.B(150, 150, 160), bx - 2, by - 7, 4, 3);
        c.DrawEllipse(Px.B(255, 196, 64), null, new Point(bx, by), 5.5, 5.5);
        Sprites.R(c, Px.B(255, 250, 220), bx - 3, by - 3, 2, 2);              // shine
    }
}

/// <summary>"Are you a boy or a girl?" - only decides whether Clawd says папа or мама.</summary>
class WhoDialog : Window
{
    public WhoDialog(Action<string> onPick)
    {
        Title = Loc.T("Новый год");
        Width = 320; SizeToContent = SizeToContent.Height; CanResize = false;
        Topmost = true; WindowStartupLocation = WindowStartupLocation.CenterScreen;

        void Pick(string v) { onPick(v); Close(); }
        Button B(string text, string v) { var b = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Stretch }; b.Click += (_, _) => Pick(v); return b; }

        Content = new StackPanel
        {
            Margin = new Thickness(16), Spacing = 10,
            Children =
            {
                new TextBlock { Text = Loc.T("Давай познакомимся! Ты мальчик или девочка? От этого зависит, как я буду к тебе обращаться."), TextWrapping = TextWrapping.Wrap },
                B(Loc.T("Мальчик (буду звать папой)"), "m"),
                B(Loc.T("Девочка (буду звать мамой)"), "f"),
                B(Loc.T("Не хочу говорить"), "-"),
            }
        };
    }
}

/// <summary>Clawd steps on the ice. glide: he does it on purpose and rides across; otherwise he slips, falls, laughs and gets up.</summary>
public class SlipScene : Scene
{
    readonly bool fall;
    readonly int dir;
    public SlipScene(bool fall, int dir) { this.fall = fall; this.dir = dir; }

    public override double Duration => fall ? 5.4 : 3.4;
    public override double WinW => 260;

    public override void Pose(Pet p)
    {
        p.Dir = dir; p.Walking = false; p.CrabDy = 0; p.Squash = 1; p.Rot = 0; p.Wave = -1; p.Eyes = Eyes.Open; p.Icon = Icon.None;
        if (!fall)
        {
            const double D = 95;
            if (T < 0.5) { p.Squash = 1 - 0.14 * Ease(Seg(T, 0, 0.5)); p.Eyes = Eyes.Happy; }
            else if (T < 2.5)
            {
                double u = Seg(T, 0.5, 2.5), v = 1 - (1 - u) * (1 - u);
                p.CrabDx = dir * D * v; p.Rot = -dir * 0.12; p.Wave = T; p.Squash = 0.94; p.Eyes = Eyes.Happy;
            }
            else
            {
                double u = Seg(T, 2.5, 3.4);
                p.CrabDx = dir * D; p.Rot = -dir * 0.12 * (1 - Ease(u)) + Math.Sin(u * 14) * 0.05 * (1 - u);
                p.Squash = 0.94 + 0.06 * Ease(u);
            }
            return;
        }

        const double Lie = 1.45;
        if (T < 0.8)                        // steps on the ice: legs go everywhere
        {
            p.CrabDx = dir * 30 * Ease(T / 0.8); p.Walking = true; p.Rot = Math.Sin(T * 25) * 0.12; p.Eyes = Eyes.Wide; p.Icon = Icon.Exclaim;
        }
        else if (T < 1.3)                   // falls on his back
        {
            double u = Ease(Seg(T, 0.8, 1.3));
            p.CrabDx = dir * (30 + 25 * u); p.Rot = -dir * Lie * u; p.CrabDy = -10 * u; p.Eyes = Eyes.Wide;
        }
        else if (T < 2.0)                   // bounces once and lies there
        {
            p.CrabDx = dir * 55; p.Rot = -dir * Lie; p.CrabDy = -10 - 3 * Math.Sin(Math.PI * Seg(T, 1.3, 1.6)); p.Eyes = Eyes.Closed;
        }
        else if (T < 3.6)                   // laughs at himself
        {
            p.CrabDx = dir * 55; p.Rot = -dir * Lie; p.CrabDy = -10; p.Eyes = Eyes.Happy; p.Squash = 1 + 0.06 * Math.Sin(T * 30); p.Wave = T;
        }
        else if (T < 4.4)                   // gets up with a hop
        {
            double u = Ease(Seg(T, 3.6, 4.4));
            p.CrabDx = dir * 55; p.Rot = -dir * Lie * (1 - u); p.CrabDy = -10 * (1 - u) - 8 * Math.Sin(Math.PI * u); p.Eyes = Eyes.Happy;
        }
        else { p.CrabDx = dir * 55; p.Eyes = Eyes.Happy; p.Squash = 1 + 0.04 * Math.Sin(T * 20); }   // shakes it off
    }

    public override void OnEnd(Pet p) { p.X += p.CrabDx * p.Scale; p.CrabDx = 0; p.Rot = 0; Activity.Add(fall ? Loc.T("Поскользнулся на льду и упал") : Loc.T("Прокатился по льду")); }

    public override void RenderFront(DrawingContext c, Pet p, double cx, double fy)
    {
        double bx = cx + p.CrabDx;
        if (!fall) { if (T > 0.5 && T < 2.3) Sprites.Bubble(c, bx, fy - 62, Loc.T("Уиии!")); }
        else if (T > 1.4 && T < 2.4) Sprites.Bubble(c, bx, fy - 52, NY.W(Loc.T("Ой…"), Loc.T("Ой, {w}…")));
        else if (T > 2.2 && T < 3.8) Sprites.Bubble(c, bx, fy - 52, Loc.T("Ха-ха-ха!"));
    }
}

/// <summary>Garland between thin poles + ice patches on the taskbar. Transparent and click-through; Clawd's window stays above it.</summary>
class DecorView : Control
{
    public double Left, Scale = 1, Right = 800;     // screen px of the taskbar strip
    readonly DateTime t0 = DateTime.UtcNow;
    const double G = 92;                            // y of the taskbar's top edge in this window

    public override void Render(DrawingContext c)
    {
        double t = (DateTime.UtcNow - t0).TotalSeconds;
        var poles = NY.Poles(Left, Right, Scale);
        double X(double px) => (px - Left) / Scale;

        // snow: falling flakes, drifts, things he has built
        double fw = Bounds.Width;
        for (int i = 0; i < 24; i++)
            Sprites.R(c, Px.B(255, 255, 255, 200), (i * 97.3 + t * 8 * (0.5 + (i % 3) * 0.3)) % fw, (i * 41.7 + t * (14 + (i % 4) * 6)) % G, 1.6, 1.6);
        if (Settings.D.IceAndSnow)
        {
            foreach (var (dl, dr) in Snow.Drifts(Left, Right, Scale)) Snow.DrawDrift(c, X(dl), X(dr), G, t);
            foreach (var b in Snow.Builds) Snow.DrawBuild(c, b.Kind, X(b.X), G + 3, b.Progress, b.Melt);
            if (Snow.Pending is { } pb) Snow.DrawBuild(c, pb.Kind, X(pb.X), G + 3, pb.Progress, 0);
        }

        // ice first (it lies on the taskbar)
        int n = 0;
        foreach (var (l, r) in Settings.D.IceAndSnow ? NY.Ice(Left, Right, Scale) : new List<(double l, double r)>())
        {
            double a = X(l), b = X(r);
            Sprites.R(c, Px.B(170, 220, 245, 235), a, G - 1, b - a, 7);
            Sprites.R(c, Px.B(255, 255, 255, 170), a + 4, G, (b - a) * 0.4, 1.5);
            Sprites.R(c, Px.B(120, 185, 225, 255), a, G + 5, b - a, 2);
            for (int k = 0; k < 4; k++)
                if (Math.Sin(t * 2 + k * 1.7 + n) > 0.75)
                    Sprites.R(c, Px.B(255, 255, 255), a + (b - a) * (0.15 + 0.22 * k), G - 3, 3, 3);   // twinkle
            n++;
        }

        // poles
        foreach (double px in poles)
        {
            double x = X(px);
            Sprites.R(c, Px.B(78, 70, 66), x - 1.5, 22, 3, G - 22);
            Sprites.R(c, Px.B(60, 54, 50), x - 4.5, G - 2, 9, 3);
            Sprites.R(c, Px.B(255, 214, 90), x - 3, 16, 6, 6);                 // little star on top
        }

        // garland: a sagging wire with blinking bulbs
        var wire = new Pen(Px.B(30, 90, 50), 1.3);
        Color[] cols = { Color.FromRgb(235, 70, 70), Color.FromRgb(255, 215, 90), Color.FromRgb(90, 210, 120), Color.FromRgb(90, 160, 255) };
        int idx = 0;
        for (int i = 0; i + 1 < poles.Count; i++)
        {
            double x0 = X(poles[i]), x1 = X(poles[i + 1]), sag = 13;
            Point prev = new(x0, 22);
            int steps = Math.Max(6, (int)((x1 - x0) / 8));
            for (int s = 1; s <= steps; s++)
            {
                double u = (double)s / steps, px2 = x0 + (x1 - x0) * u, py = 22 + sag * Math.Sin(Math.PI * u);
                var cur = new Point(px2, py);
                c.DrawLine(wire, prev, cur);
                prev = cur;
                if (s % 2 == 0 && s < steps)
                {
                    double br = 0.55 + 0.45 * Math.Sin(t * 3 + idx * 1.3);
                    var col = cols[idx % cols.Length];
                    c.DrawEllipse(new SolidColorBrush(col, 0.25 * br), null, new Point(px2, py + 4), 6, 6);   // glow
                    c.DrawEllipse(new SolidColorBrush(col, 0.45 + 0.55 * br), null, new Point(px2, py + 4), 2.6, 3.2);
                    idx++;
                }
            }
        }
    }
}

class DecorWindow : Window
{
    readonly DecorView view = new();
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(40) };
    DateTime lastGeo = DateTime.MinValue;
    IntPtr hwnd = IntPtr.Zero;
    bool yielded;   // below a Windows flyout right now

    public DecorWindow()
    {
        Content = view;
        Width = 800; Height = 100;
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
    }

    void Geometry()
    {
        lastGeo = DateTime.UtcNow;
        var scr = Screens.Primary;
        if (scr == null) return;
        var b = scr.Bounds;
        double groundPx, leftPx, rightPx, s = RenderScaling;
        if (Win.TryGetTaskbar(out var tb) && tb.Width > tb.Height && tb.Y > b.Y + b.Height / 2)
        { groundPx = tb.Y; leftPx = tb.X; rightPx = tb.Right; }
        else
        { groundPx = scr.WorkingArea.Bottom; leftPx = b.X; rightPx = b.Right; }
        view.Left = leftPx; view.Right = rightPx; view.Scale = s;
        Width = Math.Clamp((rightPx - leftPx) / s, 400, 6000); Height = 100;
        Position = new PixelPoint((int)leftPx, (int)(groundPx - 92 * s));
    }

    void OnTick()
    {
        if (!NY.On(DateTime.Now)) { if (IsVisible) Hide(); return; }
        Snow.Tick();
        if (!IsVisible)
        {
            Geometry();
            Show();
            hwnd = TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
            Win.MakeToolWindow(hwnd);
            Win.SetClickThrough(hwnd, true);   // never steals a click
            Geometry();
            Win.Raise(hwnd);                   // raised once only: Clawd's own window keeps raising itself above this one
        }
        else
        {
            bool y = Win.YieldToFlyout(hwnd);   // the tray's "^" menu etc. must stay usable
            if (yielded && !y) Win.Raise(hwnd);   // the flyout is gone: back on top (this window is raised only here)
            yielded = y;
            if ((DateTime.UtcNow - lastGeo).TotalSeconds >= 1) Geometry();
        }
        view.InvalidateVisual();
    }
}
