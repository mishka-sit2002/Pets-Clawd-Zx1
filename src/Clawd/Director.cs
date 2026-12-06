using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace Clawd;

/// <summary>
/// Shooting mode (for making trailers and quick videos). A full-screen transparent overlay draws its own copy of Clawd
/// (the real one hides) and moves him along a line YOU draw, or plays a scenario file step by step.
/// Files live in the "director" folder next to settings (tray menu: Режим съёмки > Папка съёмки). See docs/SHOOTING.en.md.
/// </summary>
static class Director
{
    public static bool Active => win != null;
    static DirectorWindow? win;

    public static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Clawd", "director");
    public static void Log(string s)
    {
        try
        {
            var p = Path.Combine(Dir, "_log.txt");
            if (File.Exists(p) && new FileInfo(p).Length > 256 * 1024) File.Delete(p);   // the log must not grow forever
            File.AppendAllText(p, $"{DateTime.Now:HH:mm:ss} {s}\n");
        }
        catch (Exception ex0) { Diag.Warn(ex0); }
    }

    public static void StartDraw() => Start(null);
    public static void PlayTrailer() => Start(Path.Combine(Dir, "trailer-0.3.0.json"));
    public static void Stop() { var w = win; win = null; try { w?.Close(); } catch (Exception ex0) { Diag.Warn(ex0); } }
    public static void OpenFolder() { try { EnsureDefaults(); Process.Start(new ProcessStartInfo(Dir) { UseShellExecute = true }); } catch (Exception ex0) { Diag.Warn(ex0); } }

    public static void ShowLetter(string? inline = null)
    {
        try { new LetterWindow(inline ?? File.ReadAllText(Path.Combine(Dir, "letter.txt"))).Show(); }
        catch (Exception e) { Log(Loc.T("письмо: ") + e.Message); }
    }

    static void Start(string? scenario)
    {
        try
        {
            Stop();
            EnsureDefaults();
            win = new DirectorWindow(scenario);   // Active is true from here on: the real Clawd hides
            win.Show();
            win.AfterShow();
        }
        catch (Exception e) { Log(Loc.T("запуск: ") + e.Message); Stop(); }
    }

    static void EnsureDefaults()
    {
        Directory.CreateDirectory(Dir);
        var t = Path.Combine(Dir, "trailer-0.3.0.json");
        if (!File.Exists(t)) File.WriteAllText(t, Loc.En ? DefaultTrailerEn : DefaultTrailer);
        var l = Path.Combine(Dir, "letter.txt");
        if (!File.Exists(l)) File.WriteAllText(l, Loc.En ? DefaultLetterEn : DefaultLetter, System.Text.Encoding.UTF8);
    }

    const string DefaultTrailer = """
{
  // Трейлер 0.3.0. Координаты: число 0..1 = доля экрана, "ground" = верх панели задач, "start" / "start-top" = меню Пуск.
  "name": "Трейлер 0.3.0",
  "size": 2,
  "steps": [
    { "do": "spawn", "x": 0.06, "y": "ground" },
    { "do": "outfit", "hat": true, "scarf": true },
    { "do": "wait", "seconds": 0.6 },
    { "do": "walk", "x": 0.92, "speed": 420 },
    { "do": "jump", "x": 0.06, "y": "ground", "height": 260, "seconds": 1.3 },
    { "do": "walk", "x": 0.30, "speed": 300 },
    { "do": "waitStart", "timeout": 12 },
    { "do": "jump", "x": "start", "y": "start-top", "height": 160, "seconds": 0.9 },
    { "do": "prop", "kind": "tree", "x": "start", "y": "start-top", "dx": 110 },
    { "do": "prop", "kind": "gifts", "x": "start", "y": "start-top", "dx": -110 },
    { "do": "pose", "eyes": "Happy", "wave": true },
    { "do": "say", "text": "С Новым годом, друг!", "seconds": 3 },
    { "do": "say", "text": "У меня для тебя письмо от команды Technologies Zx1. Открыть?", "seconds": 4 },
    { "do": "letter" },
    { "do": "wait", "seconds": 12 }
  ]
}
""";

    const string DefaultLetter = """
С Новым годом!

Привет! Это письмо от команды Technologies Zx1.

Мы с большим уважением относимся к каждому, кто пользуется нашими программами. Спасибо всем, кто скачал Clawd и другие наши приложения, кто ждал обновления и тепло принял нашего краба. Мы бесконечно вам благодарны: без вас ничего этого не было бы.

Идею, все обновления программы и многое другое сделали:
• легендарный Mishka.sit2002
• Kimi K3
• Gemini 3.8 Flash
(это ники из Discord, а не нейросети 😄)

Мы продолжаем работать и сделаем для вас ещё много интересного.

С уважением и теплом,
команда Technologies Zx1
""";

    const string DefaultTrailerEn = """
{
  // Trailer 0.3.0. Coordinates: 0..1 = screen fraction, "ground" = top of the taskbar, "start" / "start-top" = Start menu.
  "name": "Trailer 0.3.0",
  "size": 2,
  "steps": [
    { "do": "spawn", "x": 0.06, "y": "ground" },
    { "do": "outfit", "hat": true, "scarf": true },
    { "do": "wait", "seconds": 0.6 },
    { "do": "walk", "x": 0.92, "speed": 420 },
    { "do": "jump", "x": 0.06, "y": "ground", "height": 260, "seconds": 1.3 },
    { "do": "walk", "x": 0.30, "speed": 300 },
    { "do": "waitStart", "timeout": 12 },
    { "do": "jump", "x": "start", "y": "start-top", "height": 160, "seconds": 0.9 },
    { "do": "prop", "kind": "tree", "x": "start", "y": "start-top", "dx": 110 },
    { "do": "prop", "kind": "gifts", "x": "start", "y": "start-top", "dx": -110 },
    { "do": "pose", "eyes": "Happy", "wave": true },
    { "do": "say", "text": "Happy New Year, friend!", "seconds": 3 },
    { "do": "say", "text": "I have a letter for you from the Technologies Zx1 team. Open it?", "seconds": 4 },
    { "do": "letter" },
    { "do": "wait", "seconds": 12 }
  ]
}
""";

    const string DefaultLetterEn = """
Happy New Year!

Hi! This is a letter from the Technologies Zx1 team.

We deeply respect everyone who uses our programs. Thank you to everyone who downloaded Clawd and our other apps, waited for updates, and warmly welcomed our crab. We are endlessly grateful to you: without you, none of this would exist.

The idea, all app updates, and much more were made by:
• the legendary Mishka.sit2002
• Kimi K3
• Gemini 3.8 Flash
(these are Discord nicknames, not AI models 😄)

We keep working and will make many more cool things for you.

Warmly and respectfully,
Technologies Zx1 team
""";
}

/// <summary>The paper letter from the team. Its text is the file director/letter.txt: edit it as you like.</summary>
class LetterWindow : Window
{
    public LetterWindow(string text)
    {
        Title = Loc.T("Письмо от Technologies Zx1");
        Width = 520; Height = 640; CanResize = false; Topmost = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(251, 244, 230));
        var body = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 16, LineHeight = 24, Foreground = new SolidColorBrush(Color.FromRgb(60, 40, 30)) };
        var close = new Button { Content = Loc.T("Закрыть"), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        close.Click += (_, _) => Close();
        var panel = new DockPanel { Margin = new Thickness(28) };
        DockPanel.SetDock(close, Dock.Bottom);
        panel.Children.Add(close);
        panel.Children.Add(new ScrollViewer { Content = body });
        Content = panel;
    }
}

/// <summary>Transparent full-screen overlay. Draw mode: catches the mouse. Play mode: click-through.</summary>
class DirectorWindow : Window
{
    readonly DirectorView view = new();
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    readonly bool draw;
    IntPtr hwnd;
    DateTime last = DateTime.UtcNow;
    double raiseT;

    public DirectorWindow(string? scenario)
    {
        draw = scenario == null;
        Content = view;
        CanResize = false;
        SystemDecorations = SystemDecorations.None;
        Background = Brushes.Transparent;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = draw;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Geometry();
        view.DrawMode = draw;
        if (!draw) view.Load(scenario!);
        view.PathDrawn = () => { if (hwnd != IntPtr.Zero) Win.SetClickThrough(hwnd, true); };
        timer.Tick += (_, _) => OnTick();
    }

    void Geometry()
    {
        var scr = Screens.Primary;
        if (scr == null) return;
        var b = scr.Bounds;
        double s = scr.Scaling;
        Position = new PixelPoint(b.X, b.Y);
        Width = b.Width / s; Height = b.Height / s;
        double groundPx = Win.TryGetTaskbar(out var tb) && tb.Width > tb.Height && tb.Y > b.Y + b.Height / 2 ? tb.Y : scr.WorkingArea.Bottom;
        view.Setup(Width, Height, (groundPx - b.Y) / s, s, b.X, b.Y);
    }

    public void AfterShow()
    {
        hwnd = TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        Win.MakeToolWindow(hwnd);
        Geometry();
        if (!draw) Win.SetClickThrough(hwnd, true);   // play mode: never steals a click
        else Activate();
        Win.Raise(hwnd);
        timer.Start();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape) Director.Stop();
        base.OnKeyDown(e);
    }

    protected override void OnClosed(EventArgs e) { timer.Stop(); view.DisposeDoc(); base.OnClosed(e); }

    void OnTick()
    {
        var now = DateTime.UtcNow;
        double dt = Math.Min(0.1, (now - last).TotalSeconds);
        last = now;
        view.Tick(dt);
        raiseT += dt;
        if (raiseT > 0.5 && !view.DrawMode) { raiseT = 0; if (hwnd != IntPtr.Zero) Win.Raise(hwnd); }   // stay above the Start menu
        view.InvalidateVisual();
    }
}

class Prop { public string Kind = ""; public double X, Y, Pop; }

class DirectorView : Control
{
    // screen (all in DIPs, origin = top-left of the primary screen)
    double W = 1920, H = 1080, Ground = 1000, Scale = 1, OriginX, OriginY;
    double startCx, startTop; bool startFound;

    // the actor (our own Clawd)
    bool hasActor;
    double ax, ay, size = 2, squash = 1, anim, lift;
    int dir = 1;
    bool walking, hat, scarf, waving;
    Eyes eyes = Eyes.Open;

    // world
    readonly List<Prop> props = new();
    string[] bubble = Array.Empty<string>();
    double bubbleLeft, linger;

    // draw mode
    public bool DrawMode;
    public Action? PathDrawn;
    readonly List<Point> pts = new();
    bool drawing;

    // script
    List<JsonElement> steps = new();
    JsonDocument? doc;
    int idx = -1;
    Func<double, bool>? cur;

    static readonly IBrush Green1 = new SolidColorBrush(Color.FromRgb(36, 122, 64));
    static readonly IBrush Green2 = new SolidColorBrush(Color.FromRgb(28, 96, 50));
    static readonly IBrush Brown = new SolidColorBrush(Color.FromRgb(110, 72, 40));
    static readonly IBrush Gold = new SolidColorBrush(Color.FromRgb(255, 214, 64));
    static readonly IBrush Red = new SolidColorBrush(Color.FromRgb(214, 40, 40));
    static readonly IBrush Blue = new SolidColorBrush(Color.FromRgb(60, 120, 220));
    static readonly IBrush Lime = new SolidColorBrush(Color.FromRgb(70, 190, 90));
    static readonly IBrush Snow = Brushes.White;
    static readonly IBrush DrawDim = new SolidColorBrush(Color.FromArgb(40, 0, 0, 0));
    static readonly Pen PathPen = new(new SolidColorBrush(Color.FromArgb(230, 255, 140, 60)), 4, null, PenLineCap.Round);
    static readonly Pen BubblePen = new(Brushes.Black, 2);

    public void DisposeDoc() { doc?.Dispose(); doc = null; }

    public void Setup(double w, double h, double ground, double scale, double ox, double oy)
    {
        W = w; H = h; Ground = ground; Scale = scale; OriginX = ox; OriginY = oy;
        if (!startFound) { startCx = W / 2; startTop = Ground - 12 - 720; }   // where the Start menu usually is, until we see the real one
    }

    // ---------------- scenario ----------------
    public void Load(string path)
    {
        try
        {
            doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            size = Num(doc.RootElement, "size", 2);
            steps = doc.RootElement.GetProperty("steps").EnumerateArray().Select(x => x.Clone()).ToList();
        }
        catch (Exception e) { Director.Log(Loc.T("сценарий: ") + e.Message); steps = new(); }
    }

    bool NextStep()
    {
        while (++idx < steps.Count)
        {
            try { cur = Begin(steps[idx]); if (cur != null) return true; }
            catch (Exception e) { Director.Log(Loc.F("шаг {0}: {1}", idx + 1, e.Message)); }
        }
        return false;
    }

    Func<double, bool>? Begin(JsonElement s)
    {
        switch (Str(s, "do"))
        {
            case "spawn":
                (ax, ay) = Pt(s); hasActor = true; Walking(false); squash = 1;
                return _ => true;
            case "outfit":
                hat = Bool(s, "hat", hat); scarf = Bool(s, "scarf", scarf);
                return _ => true;
            case "pose":
                if (Enum.TryParse<Eyes>(Str(s, "eyes"), true, out var e)) eyes = e;
                waving = Bool(s, "wave", waving);
                return _ => true;
            case "prop":
            {
                var (x, y) = Pt(s);
                props.Add(new Prop { Kind = Str(s, "kind") ?? "tree", X = x, Y = y });
                return _ => true;
            }
            case "clearProps":
                props.Clear();
                return _ => true;
            case "wait":
            {
                double secs = Num(s, "seconds", 1), t = 0;
                return dt => (t += dt) >= secs;
            }
            case "say":
            {
                double secs = Num(s, "seconds", 3), t = 0;
                bubble = Wrap(Str(s, "text") ?? ""); bubbleLeft = secs;
                return dt => (t += dt) >= secs;
            }
            case "letter":
                Director.ShowLetter(Str(s, "text"));
                return _ => true;
            case "walk":
            {
                var (tx, ty) = Pt(s);
                double sp = Num(s, "speed", 300);
                return dt => Move(tx, ty, sp, dt);
            }
            case "path":
            {
                var list = s.GetProperty("points").EnumerateArray().Select(p => new Point(p[0].GetDouble() * W, p[1].GetDouble() * H)).ToList();
                return FollowPath(list, Num(s, "speed", 300));
            }
            case "jump":
                return Jump(s);
            case "waitStart":
            {
                double timeout = Num(s, "timeout", 10), settle = Num(s, "settle", 0.8), t = 0, seen = -1;
                return dt =>
                {
                    t += dt;
                    if (StartMenu.TryGet(out var r))
                    {
                        startFound = true;
                        startCx = (r.X + r.Width / 2.0 - OriginX) / Scale;
                        startTop = (r.Y - OriginY) / Scale;
                        seen = seen < 0 ? 0 : seen + dt;   // the Start menu slides in: wait until it has settled
                        if (seen >= settle) return true;
                    }
                    return t >= timeout;                   // never opened: carry on with the usual place
                };
            }
        }
        Director.Log(Loc.F("шаг {0}: неизвестное действие «{1}»", idx + 1, Str(s, "do")));
        return null;
    }

    void Walking(bool w) { walking = w; lift = 0; }

    (double x, double y) Pt(JsonElement s)
    {
        double x = ax, y = ay;
        if (s.TryGetProperty("x", out var vx))
            x = vx.ValueKind == JsonValueKind.Number ? vx.GetDouble() * W : vx.GetString() == "start" ? startCx : ax;
        if (s.TryGetProperty("y", out var vy))
            y = vy.ValueKind == JsonValueKind.Number ? vy.GetDouble() * H : vy.GetString() == "ground" ? Ground : vy.GetString() == "start-top" ? startTop : ay;
        return (x + Num(s, "dx", 0), y + Num(s, "dy", 0));
    }

    bool Move(double tx, double ty, double sp, double dt)
    {
        double dx = tx - ax, dy = ty - ay, d = Math.Sqrt(dx * dx + dy * dy), step = sp * dt;
        if (Math.Abs(dx) > 1) dir = dx > 0 ? 1 : -1;
        if (d <= step) { ax = tx; ay = ty; Walking(false); return true; }
        ax += dx / d * step; ay += dy / d * step; Walking(true);
        return false;
    }

    Func<double, bool> Jump(JsonElement s)
    {
        var (tx, ty) = Pt(s);
        double h = Num(s, "height", 140), secs = Math.Max(0.2, Num(s, "seconds", 0.9)), x0 = 0, y0 = 0, t = 0;
        bool init = false;
        return dt =>
        {
            if (!init) { x0 = ax; y0 = ay; init = true; if (Math.Abs(tx - x0) > 1) dir = tx > x0 ? 1 : -1; }
            t += dt; Walking(false);
            if (t < 0.15) { squash = 1 - 0.22 * (t / 0.15); return false; }               // crouch
            double u = (t - 0.15) / secs;
            if (u < 1)                                                                      // in the air
            {
                ax = x0 + (tx - x0) * u; ay = y0 + (ty - y0) * u - 4 * h * u * (1 - u);
                squash = 1 + 0.12 * Math.Sin(u * Math.PI);
                return false;
            }
            double l = t - 0.15 - secs;                                                     // landing
            ax = tx; ay = ty;
            if (l < 0.2) { squash = 0.8 + 0.2 * (l / 0.2); return false; }
            squash = 1;
            return true;
        };
    }

    Func<double, bool> FollowPath(List<Point> list, double speed)
    {
        if (list.Count < 2) return _ => true;
        ax = list[0].X; ay = list[0].Y; hasActor = true;
        int i = 1; double t = 0;
        return dt =>
        {
            t += dt;
            double left = speed * dt;
            while (left > 0 && i < list.Count)
            {
                double dx = list[i].X - ax, dy = list[i].Y - ay, d = Math.Sqrt(dx * dx + dy * dy);
                if (Math.Abs(dx) > 0.5) dir = dx > 0 ? 1 : -1;
                if (d <= left) { ax = list[i].X; ay = list[i].Y; left -= d; i++; }
                else { ax += dx / d * left; ay += dy / d * left; left = 0; }
            }
            walking = i < list.Count;
            lift = walking ? Math.Abs(Math.Sin(t * 9)) * 5 : 0;
            return i >= list.Count;
        };
    }

    // ---------------- frame ----------------
    public void Tick(double dt)
    {
        anim += dt;
        if (bubbleLeft > 0) bubbleLeft -= dt;
        foreach (var p in props) p.Pop = Math.Min(1, p.Pop + dt / 0.6);
        if (DrawMode) return;
        if (cur == null && !NextStep())
        {
            linger += dt;
            if (linger > 1.2) Director.Stop();   // the end: the overlay goes away, the real Clawd comes back
            return;
        }
        if (cur != null && cur(dt)) cur = null;
    }

    public override void Render(DrawingContext c)
    {
        if (DrawMode)
        {
            c.DrawRectangle(DrawDim, null, new Rect(0, 0, W, H));   // also lets the window catch the mouse
            if (!drawing && pts.Count == 0)
            {
                var ft = Sprites.Txt(Loc.T("Нарисуй путь для Клавда: зажми левую кнопку мыши и веди. Esc: выход"), 20, Brushes.White);
                c.DrawText(ft, new Point((W - ft.Width) / 2, 48));
            }
        }
        foreach (var p in props) DrawProp(c, p);
        if (pts.Count > 1)
        {
            for (int i = 1; i < pts.Count; i++) c.DrawLine(PathPen, pts[i - 1], pts[i]);
        }
        if (hasActor)
        {
            double fy = ay - lift;
            Sprites.Crab(c, ax, fy, dir, squash, eyes, walking, anim, waving ? anim : -1, 0, size);
            if (scarf) NY.Scarf(c, ax, fy, dir, squash, size, anim);
            if (hat) NY.Hat(c, ax, fy - 8 * Sprites.PX * squash * size, dir, anim);
            DrawBubble(c, fy);
        }
    }

    void DrawBubble(DrawingContext c, double fy)
    {
        if (bubble.Length == 0 || bubbleLeft <= 0) return;
        var fts = bubble.Select(l => Sprites.Txt(l, 18, Brushes.Black)).ToArray();
        double w = fts.Max(f => f.Width) + 26, lh = fts[0].Height, h = lh * fts.Length + 18, tail = 12;
        double x = Math.Clamp(ax, w / 2 + 8, Math.Max(w / 2 + 8, W - w / 2 - 8));
        double bottom = fy - 8 * Sprites.PX * squash * size - (hat ? 16 * size : 6) - tail;
        if (bottom - h < 6) bottom = h + 6;
        c.DrawRectangle(Brushes.White, BubblePen, new Rect(x - w / 2, bottom - h, w, h), 10, 10);
        Sprites.R(c, Brushes.White, ax - 5, bottom - 1, 10, tail);
        for (int i = 0; i < fts.Length; i++) c.DrawText(fts[i], new Point(x - w / 2 + 13, bottom - h + 9 + i * lh));
    }

    // ---------------- props (pixel art made of rectangles, like the rest) ----------------
    void DrawProp(DrawingContext c, Prop p)
    {
        double e = Ease(p.Pop);
        if (e <= 0.01) return;
        double u = Sprites.PX * size * 0.9;
        using (c.PushTransform(Matrix.CreateScale(e, e) * Matrix.CreateTranslation(p.X, p.Y)))
        {
            if (p.Kind == "gifts") Gifts(c, u); else Tree(c, u);
        }
    }

    static double Ease(double t) { t = Math.Clamp(t, 0, 1) - 1; const double k = 1.70158; return 1 + (k + 1) * t * t * t + k * t * t; }

    static void Tree(DrawingContext c, double u)
    {
        Sprites.R(c, Brown, -u, -2 * u, 2 * u, 2 * u);
        int[] w = { 9, 7, 7, 5, 5, 3, 3, 1 };   // rows from the bottom up
        double y = -2 * u;
        for (int i = 0; i < w.Length; i++) { y -= u; Sprites.R(c, i % 2 == 0 ? Green1 : Green2, -w[i] * u / 2, y, w[i] * u, u); }
        Sprites.R(c, Gold, -u / 2, y - u, u, u);   // star
        (int row, int k, IBrush b)[] baubles = { (0, -3, Red), (0, 2, Gold), (1, -1, Blue), (2, 3, Red), (3, 0, Gold), (4, -2, Blue), (5, 1, Red) };
        foreach (var (row, k, b) in baubles) Sprites.R(c, b, k * u - u / 2, -2 * u - (row + 1) * u, u, u);
    }

    static void Gifts(DrawingContext c, double u)
    {
        Box(c, u, -6, 4, 3, Red, Snow);
        Box(c, u, -1, 3, 4, Blue, Gold);
        Box(c, u, 3, 4, 2, Lime, Red);
    }

    static void Box(DrawingContext c, double u, double x0, double w, double h, IBrush body, IBrush rib)
    {
        Sprites.R(c, body, x0 * u, -h * u, w * u, h * u);
        Sprites.R(c, rib, (x0 + w / 2 - 0.5) * u, -h * u, u, h * u);
        Sprites.R(c, rib, x0 * u, (-h / 2 - 0.5) * u, w * u, u);
        Sprites.R(c, rib, (x0 + w / 2 - 1) * u, (-h - 1) * u, 2 * u, u);   // bow
    }

    // ---------------- draw mode ----------------
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if (!DrawMode || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        drawing = true; pts.Clear(); pts.Add(e.GetPosition(this));
        e.Pointer.Capture(this);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (!DrawMode || !drawing) return;
        var p = e.GetPosition(this);
        var l = pts[^1];
        double dx = p.X - l.X, dy = p.Y - l.Y;
        if (dx * dx + dy * dy >= 16) pts.Add(p);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (!DrawMode || !drawing) return;
        drawing = false;
        e.Pointer.Capture(null);
        if (pts.Count < 2) { pts.Clear(); return; }
        var path = Smooth(pts);
        SavePath(path);
        pts.Clear();
        DrawMode = false;
        hat = scarf = NY.On(DateTime.Now);
        PathDrawn?.Invoke();                    // the overlay becomes click-through
        cur = FollowPath(path, 300);
    }

    static List<Point> Smooth(List<Point> p)
    {
        var r = new List<Point>(p);
        for (int k = 0; k < 2; k++)
        {
            var n = new List<Point>(r);
            for (int i = 1; i < r.Count - 1; i++) n[i] = new Point((r[i - 1].X + r[i].X + r[i + 1].X) / 3, (r[i - 1].Y + r[i].Y + r[i + 1].Y) / 3);
            r = n;
        }
        return r;
    }

    /// <summary>Remembers the line as a ready scenario step (director/last-path.json): paste it into a scenario.</summary>
    void SavePath(List<Point> path)
    {
        try
        {
            string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
            var items = path.Where((_, i) => i % 3 == 0 || i == path.Count - 1).Select(p => $"[{F(p.X / W)},{F(p.Y / H)}]");
            File.WriteAllText(Path.Combine(Director.Dir, "last-path.json"), $"{{ \"do\": \"path\", \"speed\": 300, \"points\": [{string.Join(",", items)}] }}\n");
        }
        catch (Exception ex0) { Diag.Warn(ex0); }
    }

    // ---------------- helpers ----------------
    static string[] Wrap(string s, int max = 26)
    {
        var lines = new List<string>(); var line = "";
        foreach (var word in s.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.Length > 0 && line.Length + 1 + word.Length > max) { lines.Add(line); line = word; }
            else line = line.Length == 0 ? word : line + " " + word;
        }
        if (line.Length > 0) lines.Add(line);
        return lines.ToArray();
    }

    static string? Str(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    static double Num(JsonElement e, string k, double d) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : d;
    static bool Bool(JsonElement e, string k, bool d) => e.TryGetProperty(k, out var v) && (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.False) ? v.GetBoolean() : d;
}
