using Avalonia;
using Avalonia.Media;

namespace Clawd;

/// <summary>
/// Snow on the taskbar: drifts, things Clawd builds from it (snowman / fort), mittens and frozen hands.
/// Clawd goes out to play WITHOUT mittens; after a while his hands freeze and he asks the user (мама/папа) for help.
/// A click sends him home (the door at the end of the taskbar): he puts the mittens on and goes on playing.
/// </summary>
static class Snow
{

    public const int MaxBuilds = 6;   // it is winter: nothing melts, the oldest build is only replaced when there are more than this

    public sealed class Built
    {
        public double X, Progress;   // X = screen px of the middle of the build
        public int Kind;             // 0 snowman, 1 fort
        public DateTime Born = DateTime.UtcNow;
        public Built(double x, int kind, double progress) { X = x; Kind = kind; Progress = progress; }
        public double Age => (DateTime.UtcNow - Born).TotalSeconds;
        public double Melt => 0;
    }

    public static readonly List<Built> Builds = new();
    public static Built? Pending;   // half-built thing while he runs home for his mittens

    public static void Add(double x, int kind, double progress)
    {
        Builds.Add(new Built(x, kind, progress));
        while (Builds.Count > MaxBuilds) Builds.RemoveAt(0);
    }

    public static void Tick()
    {
        if (Pending != null && Pending.Age > 300) Pending = null;
    }

    // ---- layout: a drift in the middle of every EVEN span between two poles (the ice is in the odd ones) ----
    public static List<(double l, double r)> Drifts(double minX, double maxX, double s)
    {
        var p = NY.Poles(minX, maxX, s);
        var res = new List<(double l, double r)>();
        for (int i = 0; i + 1 < p.Count; i += 2)
        {
            double m = (p[i] + p[i + 1]) / 2;
            res.Add((m - 45 * s, m + 45 * s));
        }
        return res;
    }

    public static bool InDrift(double x, double minX, double maxX, double s)
    {
        foreach (var (l, r) in Drifts(minX, maxX, s)) if (x >= l && x <= r) return true;
        return false;
    }

    static double Seg(double t, double a, double b) => Math.Clamp((t - a) / (b - a), 0, 1);

    // ---- drawing ----
    public static void DrawDrift(DrawingContext c, double l, double r, double g, double t)
    {
        var white = Px.B(244, 247, 253);
        for (double x = l; x < r; x += 3)
        {
            double u = (x - l) / (r - l), h = 11 * Math.Sin(Math.PI * u) + 1.5 * Math.Sin(x * 0.9);
            if (h < 1) continue;
            Sprites.R(c, white, x, g + 2 - h, 3.2, h + 3);
        }
        Sprites.R(c, Px.B(200, 214, 236), l + 4, g + 3, r - l - 8, 2);
        for (int k = 0; k < 4; k++)
            if (Math.Sin(t * 2.3 + k * 2.1 + l) > 0.8) Sprites.R(c, Px.B(255, 255, 255), l + (r - l) * (0.2 + 0.2 * k), g - 6, 2, 2);
    }

    static void Ball(DrawingContext c, double x, double y, double r, double k)
    {
        r *= k;
        if (r < 0.6) return;
        c.DrawEllipse(Px.B(200, 214, 236), null, new Point(x, y + 0.8), r + 0.8, r + 0.8);
        c.DrawEllipse(Px.B(247, 250, 255), null, new Point(x, y), r, r);
    }

    static void Snowman(DrawingContext c, double cx, double gy, double p)
    {
        Ball(c, cx, gy - 9, 9, Seg(p, 0, 0.35));
        Ball(c, cx, gy - 23, 7, Seg(p, 0.35, 0.65));
        Ball(c, cx, gy - 33, 5, Seg(p, 0.65, 0.85));
        if (Seg(p, 0.85, 1) <= 0) return;
        var coal = Px.B(30, 30, 36);
        Sprites.R(c, coal, cx - 2.5, gy - 35, 1.6, 1.6); Sprites.R(c, coal, cx + 1, gy - 35, 1.6, 1.6);
        Sprites.R(c, Px.B(255, 140, 30), cx - 0.5, gy - 33, 4, 1.6);                                     // carrot
        Sprites.R(c, coal, cx - 1, gy - 24, 2, 2); Sprites.R(c, coal, cx - 1, gy - 20, 2, 2);            // buttons
        Px.Line(c, Px.B(110, 72, 44), cx - 7, gy - 24, cx - 14, gy - 29, 1.2);                           // stick arms
        Px.Line(c, Px.B(110, 72, 44), cx + 7, gy - 24, cx + 14, gy - 29, 1.2);
        Sprites.R(c, Px.B(205, 40, 50), cx - 6, gy - 29, 12, 2.2);                                       // scarf
        Sprites.R(c, Px.B(40, 40, 50), cx - 5, gy - 38, 10, 2); Sprites.R(c, Px.B(40, 40, 50), cx - 3.5, gy - 43, 7, 5);   // hat
    }

    static void Fort(DrawingContext c, double cx, double gy, double p)
    {
        // 5 rows: towers on both sides (5 high), a wall between them (3 high); bricks appear bottom to top
        const int total = 22;
        int shown = (int)(Math.Clamp(p, 0, 1) * total + 0.001), n = 0;
        var white = Px.B(247, 250, 255); var edge = Px.B(200, 214, 236);
        void Brick(double x, int row)
        {
            if (n++ >= shown) return;
            Sprites.R(c, edge, x, gy - (row + 1) * 5, 7.6, 5);
            Sprites.R(c, white, x, gy - (row + 1) * 5, 7.6, 4.2);
        }
        for (int row = 0; row < 5; row++)
        {
            Brick(cx - 24, row);
            if (row < 3) for (int k = 0; k < 4; k++) Brick(cx - 16 + k * 8, row);
            Brick(cx + 16, row);
        }
        if (shown >= total)   // flag on the left tower
        {
            Sprites.R(c, Px.B(110, 72, 44), cx - 21, gy - 36, 1.2, 11);
            Sprites.R(c, Px.B(205, 40, 50), cx - 20, gy - 36, 7, 4);
        }
    }

    public static void DrawBuild(DrawingContext c, int kind, double cx, double gy, double prog, double melt)
    {
        var m = Matrix.CreateTranslation(-cx, -gy) * Matrix.CreateScale(1, 1 - 0.85 * melt) * Matrix.CreateTranslation(cx, gy);
        using (c.PushTransform(m))
        {
            if (kind == 0) Snowman(c, cx, gy, prog); else Fort(c, cx, gy, prog);
        }
    }

    /// <summary>Mittens (kind 1) or blue frozen hands (kind 2) on Clawd's claws. Same coordinates as Sprites.Crab.</summary>
    public static void Claws(DrawingContext c, double x, double feetY, int dir, double squash, double size, int kind, double t)
    {
        const double P = Sprites.PX;
        using (c.PushTransform(Matrix.CreateScale(dir * size, squash * size) * Matrix.CreateTranslation(x, feetY)))
        {
            double ox = -6.5 * P, oy = -8 * P;
            var main = kind == 1 ? Px.B(205, 40, 50) : Px.B(140, 205, 255);
            var cuff = kind == 1 ? Px.B(248, 248, 248) : Px.B(220, 240, 255);
            Sprites.R(c, main, ox, oy + 2 * P, 2 * P, 2 * P); Sprites.R(c, main, ox + 11 * P, oy + 2 * P, 2 * P, 2 * P);
            Sprites.R(c, cuff, ox + 2 * P - 1.5, oy + 2 * P, 1.5, 2 * P); Sprites.R(c, cuff, ox + 11 * P, oy + 2 * P, 1.5, 2 * P);
            if (kind == 2 && Math.Sin(t * 9) > 0.3)   // ice sparkles
            {
                Sprites.R(c, Px.B(255, 255, 255), ox - 1, oy + 1.5 * P, 2, 2);
                Sprites.R(c, Px.B(255, 255, 255), ox + 12.5 * P, oy + 3 * P, 2, 2);
            }
        }
    }
}

/// <summary>Clawd plays in the snow and builds something. Without mittens his hands freeze: he asks for help and waits for a click.</summary>
public class SnowPlayScene : Scene
{
    const double Work = 14;   // seconds of work for a whole build
    readonly int kind;
    readonly bool cold;       // no mittens: he will freeze
    readonly double prog0, freezeAt, workEnd;
    double end, prog;
    bool helped;

    public SnowPlayScene(int kind, bool warm = false)
    {
        this.kind = kind; prog0 = 0;
        if (warm) { cold = false; freezeAt = double.MaxValue; workEnd = 0.8 + Work; end = workEnd + 2.2; }   // mittens on: no freezing
        else { cold = true; freezeAt = 0.8 + 0.45 * Work; workEnd = freezeAt; end = freezeAt + 14; }   // he waits for help for 14 seconds
    }

    SnowPlayScene(Snow.Built b)
    {
        kind = b.Kind; cold = false; prog0 = b.Progress;
        freezeAt = double.MaxValue; workEnd = 0.8 + (1 - prog0) * Work;
        end = workEnd + 2.2;
    }

    /// <summary>He is back from home with mittens on: carries on with the half-built thing.</summary>
    public static SnowPlayScene? Resume()
    {
        var b = Snow.Pending;
        Snow.Pending = null;
        return b == null ? null : new SnowPlayScene(b);
    }

    public override double Duration => end;
    public override double WinW => 260;

    public bool WaitingHelp => cold && !helped && T >= freezeAt && T < end;
    public void Help() { if (!WaitingHelp) return; helped = true; end = T + 2.2; }

    public override void Pose(Pet p)
    {
        p.Dir = 1; p.Walking = false; p.Squash = 1; p.CrabDx = 0; p.CrabDy = 0; p.Eyes = Eyes.Open; p.Wave = -1; p.Icon = Icon.None; p.Frozen = false;
        if (T < 0.8) { p.Eyes = Eyes.Happy; p.Squash = 1 - 0.1 * Math.Sin(Seg(T, 0, 0.8) * Math.PI); }
        else if (T < workEnd)   // scooping and packing the snow
        {
            p.Eyes = Eyes.Happy; p.Wave = T; p.Squash = 1 + 0.05 * Math.Sin(T * 10); p.CrabDy = -Math.Abs(Math.Sin(T * 5)) * 2;
        }
        prog = cold ? 0.45 * Seg(T, 0.8, freezeAt) : Lerp(prog0, 1, Seg(T, 0.8, workEnd));

        if (cold && T >= freezeAt)   // frozen hands: shivering
        {
            p.Frozen = true; p.Eyes = helped ? Eyes.Open : Eyes.Sad;
            p.Squash = 1 + 0.03 * Math.Sin(T * 45); p.CrabDx = Math.Sin(T * 50) * 1.2;
            if (!helped) p.Icon = Icon.Exclaim;
        }
        else if (!cold && T >= workEnd) { p.Eyes = Eyes.Happy; p.CrabDy = -Math.Abs(Math.Sin(T * 9)) * 4; p.Wave = T; }
    }

    public override void RenderBack(DrawingContext c, Pet p, double cx, double fy) =>
        Snow.DrawBuild(c, kind, cx + 62, fy - 3, prog, 0);

    public override void RenderFront(DrawingContext c, Pet p, double cx, double fy)
    {
        string? say = null;
        if (cold && !helped && T > end - 2.5) say = Loc.T("Сам за варежками!");
        else if (cold && T >= freezeAt) say = helped ? NY.W(Loc.T("Хорошо!"), Loc.T("Хорошо, {w}!")) : NY.W(Loc.T("Мои руки!"), Loc.T("{W}, у меня замёрзли руки!"));
        else if (!cold && T >= workEnd) say = Loc.T("Готово!");
        else if (T > 1.0 && T < 2.6) say = cold ? Loc.T("Лепим!") : Loc.T("Продолжаем!");
        if (say != null) Sprites.Bubble(c, cx + p.CrabDx, fy - 46 + p.CrabDy - (NY.On(DateTime.Now) ? 24 : 0), say);
    }

    public override void OnEnd(Pet p)
    {
        p.Frozen = false;
        double x = p.X + 62 * p.Scale;
        if (!cold) { Snow.Add(x, kind, 1); p.Mittens = false; Activity.Add(Loc.T(kind == 0 ? "Слепил снеговика" : "Построил снежную крепость")); return; }          // finished: it stays for a while, the mittens come off
        Snow.Pending = new Snow.Built(x, kind, 0.45);   // clicked or not: he runs home for the mittens himself
        p.BeginMittenTrip(p.X);
    }
}

/// <summary>He walks into the entrance (at the end of the taskbar), comes out with mittens on and goes back to play.</summary>
public class MittenHomeScene : Scene
{
    public override double Duration => 8.6;
    public override double WinW => 300;

    const double DoorDx = EnterGameScene.DoorDx;
    double open, grow;
    string? say;

    public override void OnEnd(Pet p) { p.Mittens = true; p.TripNext(); }

    public override void Pose(Pet p)
    {
        p.Dir = 1; p.Walking = false; p.Squash = 1; p.CrabDx = 0; p.CrabDy = 0; p.Eyes = Eyes.Open; p.Wave = -1; p.Size = 1; p.Hidden = false; p.Frozen = true;
        say = null;
        grow = Ease(Seg(T, 0, 0.9)) * (1 - Ease(Seg(T, 7.8, 8.6)));
        open = Ease(Seg(T, 0.9, 1.7)) * (1 - Ease(Seg(T, 3.4, 4.0))) + Ease(Seg(T, 5.2, 5.8)) * (1 - Ease(Seg(T, 6.6, 7.2)));

        if (T >= 1.7 && T < 2.7) { p.CrabDx = DoorDx * Ease(Seg(T, 1.7, 2.7)); p.Walking = true; }
        else if (T >= 2.7 && T < 6.5) p.CrabDx = DoorDx;
        else if (T >= 6.5) { p.CrabDx = DoorDx * (1 - Ease(Seg(T, 6.5, 7.3))); p.Dir = -1; p.Walking = T < 7.3; }

        if (T >= 2.7 && T < 3.4) { double k = Ease(Seg(T, 2.7, 3.4)); p.Size = 1 - 0.55 * k; p.CrabDy = -5 * k; p.Walking = true; }
        else if (T >= 3.4 && T < 5.8) p.Hidden = true;
        else if (T >= 5.8 && T < 6.5) { double k = Ease(Seg(T, 5.8, 6.5)); p.Size = 0.45 + 0.55 * k; p.CrabDy = -5 * (1 - k); p.Walking = true; }

        p.Mittens = T >= 5.8;   // they appear on his claws as he comes out
        p.Frozen = T < 5.8;
        if (T >= 7.3) { p.Eyes = Eyes.Happy; p.Wave = T - 7.3; say = Loc.T("Теперь не замёрзну!"); }
    }

    public override void RenderBack(DrawingContext c, Pet p, double cx, double fy) => TrayDoor.Draw(c, cx + DoorDx, fy, grow, open, false);

    public override void RenderFront(DrawingContext c, Pet p, double cx, double fy)
    {
        TrayDoor.Draw(c, cx + DoorDx, fy, grow, open, true);
        if (say != null) Sprites.Bubble(c, cx + p.CrabDx, fy - 46 + p.CrabDy - 24, say);
    }
}
