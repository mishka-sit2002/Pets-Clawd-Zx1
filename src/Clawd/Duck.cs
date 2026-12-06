using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
#if WINDOWS_AUDIO
using NAudio.Wave;
#endif

namespace Clawd;

/// <summary>
/// Rubber duck (the Dec 3 box of the advent calendar). After the user has taken her out of the box she moves in for good:
/// she stands on the taskbar right next to Clawd's feelings tab, quacks when clicked and can be dressed up
/// (Santa hat, scarf: right click). What the user chose is kept in settings.json.
/// </summary>
static class Duck
{
    public static bool Pending;            // her box was opened: she moves in when the outing ends
    public static event Action? MovedIn;

    // 12 columns, faces right. Y = body, D = shade, O = beak, K = eye
    public static readonly string[] Rows =
    {
        "....YYYY....",
        "...YYYYYY...",
        "...YYYKYOO..",
        "...YYYYYOOO.",
        "....YYYYY...",
        "YY.YYYYYYY..",
        "YYYYYYYYYYY.",
        "YYYDDDDYYYY.",
        ".YYYDDDDYYY.",
        "..YYYYYYYY..",
    };
    // same, eyes closed (blink)
    public static readonly string[] Blink = Rows.Select(r => r.Replace('K', 'Y')).ToArray();

    // Santa hat: 5 rows, its last two rows sit on duck rows 0 and 1 (the first three are above her head)
    public static readonly string[] HatRows =
    {
        "......WW....",
        ".....RRR....",
        "....RRRRR...",
        "...RRRRRRR..",
        "..WWWWWWWW..",
    };
    // scarf: 3 rows, they sit on duck rows 4..6 (neck and chest)
    public static readonly string[] ScarfRows =
    {
        "...BBWBBWB..",
        "........BW..",
        "........WB..",
    };

    // while she is "out" of the box on the taskbar she waddles, hops and says кря-кря (Fx.Quack)
    public static readonly Art Sprite = new("Rubber duck", "Y=FFD21F D=E0A800 O=FF8A1F", Rows)
        { Amp = 90, Spd = 0.6, Hop = 3, HopHz = 2.2, Fx = Fx.Quack };
    public static readonly Art Hat = new("Santa hat", "R=D62828", HatRows);
    public static readonly Art Scarf = new("Scarf", "B=3B7DD8", ScarfRows);

    public static void Adopt()
    {
        Settings.D.DuckAdopted = true;
        Settings.D.DuckShown = true;
        Settings.Save();
        Activity.Add(Loc.T("Уточка поселилась на панели"));
        MovedIn?.Invoke();
    }
}

/// <summary>A quack made out of maths (no sound file needed): a falling, nasal, buzzing tone. Windows (NAudio) and Linux (paplay); silent at night.</summary>
static class QuackSound
{
    const int Rate = 44100;
    static byte[]? one, two;
#if WINDOWS_AUDIO
    static int active;
#endif

    public static void Play(bool twice)
    {
#if WINDOWS_AUDIO
        int h = DateTime.Now.Hour;
        if (h >= 22 || h < 8 || Volatile.Read(ref active) >= 2) return;   // night: the same hours as Clawd's sleep
        WasapiOut? o = null;
        MemoryStream? ms = null;
        RawSourceWaveStream? ws = null;
        bool counted = false;
        try
        {
            var pcm = twice ? (two ??= Make(2)) : (one ??= Make(1));
            ms = new MemoryStream(pcm, writable: false);
            ws = new RawSourceWaveStream(ms, new WaveFormat(Rate, 16, 1));
            o = new WasapiOut();
            o.Init(ws);
            var keepO = o; var keepWs = ws; var keepMs = ms;
            o.PlaybackStopped += (_, _) =>
            {
                Interlocked.Decrement(ref active);
                try { keepO.Dispose(); keepWs.Dispose(); keepMs.Dispose(); } catch (Exception ex0) { Diag.Warn(ex0); }
            };
            Interlocked.Increment(ref active); counted = true;
            o.Play();
        }
        catch
        {
            if (counted) Interlocked.Decrement(ref active);
            try { o?.Dispose(); ws?.Dispose(); ms?.Dispose(); } catch (Exception ex0) { Diag.Warn(ex0); }
        }
#else
        if (!OperatingSystem.IsLinux()) return;
        int h = DateTime.Now.Hour;
        if (h >= 22 || h < 8) return;
        var pcm = twice ? (two ??= Make(2)) : (one ??= Make(1));
        _ = Task.Run(() =>
        {
            try
            {
                using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("paplay", "--raw --rate=44100 --format=s16le --channels=1") { RedirectStandardInput = true, UseShellExecute = false, CreateNoWindow = true })!;
                p.StandardInput.BaseStream.Write(pcm, 0, pcm.Length);
                p.StandardInput.Close();
                p.WaitForExit(3000);
            }
            catch (Exception ex0) { Diag.Warn(ex0); }   // no paplay installed: stay silent
        });
#endif
    }

    /// <summary>n quacks in a row as 16-bit mono PCM.</summary>
    static byte[] Make(int n)
    {
        const double dur = 0.26, gap = 0.09;
        int syl = (int)(dur * Rate);
        int len = (int)((n * dur + (n - 1) * gap + 0.05) * Rate);
        var buf = new double[len];
        var rnd = new Random(7);
        for (int q = 0; q < n; q++)
        {
            int start = (int)(q * (dur + gap) * Rate);
            double f0 = q == 0 ? 540 : 500, ph = 0;
            for (int i = 0; i < syl && start + i < len; i++)
            {
                double t = i / (double)Rate, u = t / dur;
                double f = f0 * (1 - 0.28 * Math.Pow(u, 0.7));       // the pitch falls
                ph += 2 * Math.PI * f / Rate;
                double s = 0;
                for (int k = 1; k <= 18; k++)                          // harmonics, boosted around two "nasal" formants
                {
                    double fk = f * k;
                    if (fk > 6000) break;
                    double g = Math.Exp(-Math.Pow((fk - 950) / 420, 2)) + 0.75 * Math.Exp(-Math.Pow((fk - 2100) / 650, 2)) + 0.06;
                    s += g / Math.Sqrt(k) * Math.Sin(k * ph);
                }
                double am = 0.6 + 0.4 * Math.Sin(2 * Math.PI * 70 * t);   // the buzz of a quack
                double env = Math.Min(1, t / 0.006) * Math.Exp(-3.2 * u) * Math.Min(1, (dur - t) / 0.02);
                double click = t < 0.012 ? (rnd.NextDouble() * 2 - 1) * (1 - t / 0.012) * 0.5 : 0;   // the "k" at the start
                buf[start + i] += (s * am + click) * env;
            }
        }
        double peak = 1e-9;
        foreach (var x in buf) peak = Math.Max(peak, Math.Abs(x));
        var pcm = new byte[len * 2];
        for (int i = 0; i < len; i++)
        {
            short v = (short)(buf[i] / peak * 0.4 * short.MaxValue);   // 0.4: a polite volume
            pcm[i * 2] = (byte)(v & 0xFF);
            pcm[i * 2 + 1] = (byte)((v >> 8) & 0xFF);
        }
        return pcm;
    }
}

class DuckView : Control
{
    public const double K = 4.2, W0 = 72, H0 = 70, BX = 36;   // cell size, normal window size, duck's centre x

    static string[] Quacks => new[] { Loc.T("Кря!"), Loc.T("Кря-кря!"), Loc.T("Кря?"), Loc.T("Кря!!") };
    static string[] Jokes => new[]
    {
        Loc.T("Расскажи мне, что сломалось"), Loc.T("Это не баг, а фича. Кря"), Loc.T("Ты пробовал перезапустить?"), Loc.T("Объясни мне свой код, кря"),
    };

    double t, click = -1, blink = -1, nextBlink = 3, sayT, lastClickT = -10;
    int combo;
    string? say;

    public void Say(string text, double seconds) { say = text; sayT = seconds; }

    public void Greet() { click = 0; Say(Loc.T("Кря! Теперь я тут живу"), 3.5); }

    public void Quack()
    {
        combo = t - lastClickT < 1.3 ? combo + 1 : 1;
        lastClickT = t; click = 0;
        string text = combo >= 6 ? Loc.T("КРЯ-КРЯ-КРЯ!!!")
            : Random.Shared.NextDouble() < 0.18 ? Jokes[Random.Shared.Next(Jokes.Length)]
            : Quacks[Random.Shared.Next(Quacks.Length)];
        Say(text, combo >= 6 ? 2.2 : 1.9);
        QuackSound.Play(combo % 3 == 0);
    }

    public void Update(double dt)
    {
        t += dt;
        if (click >= 0) { click += dt; if (click > 0.5) click = -1; }
        if (say != null) { sayT -= dt; if (sayT <= 0) say = null; }
        if (blink >= 0) { blink += dt; if (blink > 0.14) blink = -1; }
        else { nextBlink -= dt; if (nextBlink <= 0) { blink = 0; nextBlink = 2.5 + Random.Shared.NextDouble() * 4; } }
    }

    /// <summary>The window is small while she is quiet and grows while a speech bubble is shown.</summary>
    public Size Need()
    {
        if (say == null) return new Size(W0, H0);
        double w = Sprites.Txt(say, 12, Brushes.Black).Width + 14;
        return new Size(Math.Max(W0, Math.Max(BX, w / 2 + 2) + w / 2 + 4), H0 + 36);
    }

    public override void Render(DrawingContext c)
    {
        double feet = Need().Height - 4, lift = 0, sx = 1, sy = 1 + 0.015 * Math.Sin(t * 2.6);
        if (click >= 0 && click < 0.4)   // quack: squash, hop, stretch
        {
            double u = click / 0.4, q = Math.Sin(2 * Math.PI * u) * 0.10;
            lift = 9 * Math.Sin(Math.PI * u); sx = 1 + q; sy = 1 - q;
        }
        using (c.PushTransform(Matrix.CreateTranslation(-BX, -feet) * Matrix.CreateScale(sx, sy) * Matrix.CreateTranslation(BX, feet - lift)))
        {
            MascotArt.Map(c, Duck.Sprite, blink >= 0 ? Duck.Blink : Duck.Rows, BX, feet, K, 0);
            if (Settings.D.DuckScarf) MascotArt.Map(c, Duck.Scarf, Duck.ScarfRows, BX, feet - 3 * K, K, 0);
            if (Settings.D.DuckHat) MascotArt.Map(c, Duck.Hat, Duck.HatRows, BX, feet - 8 * K, K, 0);
        }
        if (say != null)
        {
            double w = Sprites.Txt(say, 12, Brushes.Black).Width + 14;
            double top = feet - (Settings.D.DuckHat ? 13 : 10) * K;
            Sprites.Bubble(c, Math.Max(BX, w / 2 + 2), top - 3, say);
        }
    }
}

/// <summary>Small topmost window at the left end of the taskbar, right of Clawd's feelings tab. Left click = quack, right click = menu.</summary>
class DuckWindow : Window
{
    readonly DuckView view = new();
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    DateTime last = DateTime.UtcNow, lastGeo = DateTime.MinValue;
    IntPtr hwnd = IntPtr.Zero;
    double groundPx, leftPx;

    public DuckWindow()
    {
        Content = view;
        Width = DuckView.W0; Height = DuckView.H0;
        CanResize = false;
        SystemDecorations = SystemDecorations.None;
        Background = Brushes.Transparent;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        WindowStartupLocation = WindowStartupLocation.Manual;

        PointerPressed += (_, e) =>
        {
            var p = e.GetCurrentPoint(this).Properties;
            if (p.IsLeftButtonPressed) view.Quack();
            else if (p.IsRightButtonPressed) OpenMenu();
        };

        Duck.MovedIn += () => view.Greet();
        World.OutingDone += () =>   // the user has just taken her out of the box: from now on she lives here
        {
            if (!Duck.Pending) return;
            Duck.Pending = false;
            Duck.Adopt();
        };

        timer.Tick += (_, _) => OnTick();
        timer.Start();
    }

    static MenuItem Toggle(string title, bool on, Action<bool> set)
    {
        var m = new MenuItem { Header = (on ? "[x] " : "[ ] ") + title };
        m.Click += (_, _) => { set(!on); Settings.Save(); };
        return m;
    }

    void OpenMenu()
    {
        var d = Settings.D;
        var hide = new MenuItem { Header = Loc.T("Спрятать уточку") };
        hide.Click += (_, _) => { d.DuckShown = false; Settings.Save(); };
        var menu = new ContextMenu
        {
            ItemsSource = new List<Control>
            {
                Toggle(Loc.T("Шапка Деда Мороза"), d.DuckHat, v => d.DuckHat = v),
                Toggle(Loc.T("Шарф"), d.DuckScarf, v => d.DuckScarf = v),
                new Separator(),
                hide,
            }
        };
        menu.Open(view);
    }

    void Geometry()
    {
        lastGeo = DateTime.UtcNow;
        var scr = Screens.Primary;
        if (scr == null) return;
        var b = scr.Bounds;
        if (Win.TryGetTaskbar(out var tb) && tb.Width > tb.Height && tb.Y > b.Y + b.Height / 2)
        { groundPx = tb.Y; leftPx = tb.X; }
        else
        { groundPx = scr.WorkingArea.Bottom; leftPx = b.X; }
        Win.Raise(hwnd);
    }

    void OnTick()
    {
        var utc = DateTime.UtcNow;
        double dt = Math.Min((utc - last).TotalSeconds, 0.1); last = utc;

        if (!(Settings.D.DuckAdopted && Settings.D.DuckShown)) { if (IsVisible) Hide(); return; }
        if (!IsVisible)
        {
            Show();
            hwnd = TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
            Win.MakeToolWindow(hwnd);
            lastGeo = DateTime.MinValue;
        }
        if ((utc - lastGeo).TotalSeconds >= 1) Geometry();

        view.Update(dt);
        var need = view.Need();
        if (Math.Abs(Width - need.Width) > 0.5) Width = need.Width;
        if (Math.Abs(Height - need.Height) > 0.5) Height = need.Height;

        double s = RenderScaling;
        // 58 DIPs from the left edge: just right of the feelings tab; her feet stand on the top edge of the taskbar
        Position = new PixelPoint((int)(leftPx + 58 * s), (int)(groundPx + 4 * s - need.Height * s));
        view.InvalidateVisual();
    }
}
