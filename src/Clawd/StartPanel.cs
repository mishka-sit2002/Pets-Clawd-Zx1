using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace Clawd;

/// <summary>What Clawd has been up to: shown in the "Недавние" list of the Start-menu panel.</summary>
static class Activity
{
    public static readonly List<(DateTime t, string text)> Items = new();
    public static void Add(string text) { Items.Insert(0, (DateTime.Now, text)); if (Items.Count > 20) Items.RemoveAt(Items.Count - 1); }
    public static string Ago(DateTime t)
    {
        var m = (DateTime.Now - t).TotalMinutes;
        return m < 1 ? Loc.T("только что") : m < 60 ? Loc.F("{0} мин назад", (int)m) : Loc.F("{0} ч назад", (int)(m / 60));
    }
}

/// <summary>
/// Windows has no API that lets an app add a panel INSIDE the Start menu (the phone panel is built into Windows).
/// So this watches for the Start menu (process StartMenuExperienceHost) and, while it is open, shows Clawd's own
/// panel right next to it, on the opposite side from the phone panel.
/// </summary>
static class StartMenu
{
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);

    static uint lastPid; static bool lastIsStart;

    public static bool TryGet(out PixelRect rect)
    {
        rect = default;
        if (!OperatingSystem.IsWindows()) return false;
        var h = GetForegroundWindow();
        if (h == IntPtr.Zero) return false;
        GetWindowThreadProcessId(h, out uint pid);
        if (pid != lastPid)
        {
            lastPid = pid;
            try { using var proc = Process.GetProcessById((int)pid); lastIsStart = proc.ProcessName.Equals("StartMenuExperienceHost", StringComparison.OrdinalIgnoreCase); }
            catch { lastIsStart = false; }
        }
        if (!lastIsStart || !GetWindowRect(h, out var r)) return false;
        int w = r.Right - r.Left, hh = r.Bottom - r.Top;
        if (w < 250 || hh < 250) return false;
        rect = new PixelRect(r.Left, r.Top, w, hh);
        return true;
    }
}

/// <summary>Clawd, drawn live.</summary>
class CrabView : Control
{
    double anim;
    readonly DispatcherTimer t = new() { Interval = TimeSpan.FromMilliseconds(50) };

    public CrabView()
    {
        Width = 130; Height = 90;
        t.Tick += (_, _) => { anim += 0.05; InvalidateVisual(); };
        AttachedToVisualTree += (_, _) => t.Start();
        DetachedFromVisualTree += (_, _) => t.Stop();
    }

    public override void Render(DrawingContext c)
    {
        const double fy = 84, size = 1.7;
        Sprites.Crab(c, 65, fy, 1, 1, Eyes.Happy, false, anim, -1, 0, size);
        if (NY.On(DateTime.Now))
        {
            double top = fy - 8 * Sprites.PX * size;
            using (c.PushTransform(Matrix.CreateTranslation(-65, -top) * Matrix.CreateScale(size, size) * Matrix.CreateTranslation(65, top)))
                NY.Hat(c, 65, top, 1, anim);
        }
    }
}

/// <summary>The panel that appears to the left of the Start menu while it is open: avatar, status, actions, recent events.</summary>
class StartPanelWindow : Window
{
    const double W = 320;
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(150) };
    readonly TextBlock status = new() { Opacity = 0.75, FontSize = 12 };
    readonly ProgressBar hunger = new() { Minimum = 0, Maximum = 100, Height = 6 };
    readonly ProgressBar love = new() { Minimum = 0, Maximum = 100, Height = 6 };
    readonly StackPanel recent = new() { Spacing = 8 };
    readonly List<(Border tile, Opt o)> tiles = new();
    DateTime lastSeen = DateTime.MinValue, lastRefresh = DateTime.MinValue;
    IntPtr hwnd = IntPtr.Zero;
    Border card = null!;
    LayoutTransformControl box = null!;

    public StartPanelWindow()
    {
        Width = W; Height = 700; CanResize = false;
        SystemDecorations = SystemDecorations.None;
        Background = Brushes.Transparent;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.AcrylicBlur, WindowTransparencyLevel.Transparent };
        Topmost = true; ShowInTaskbar = false; ShowActivated = false;
        WindowStartupLocation = WindowStartupLocation.Manual;

        var avatar = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Spacing = 2 };
        avatar.Children.Add(new CrabView());
        avatar.Children.Add(new TextBlock { Text = "Clawd", FontSize = 18, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center });
        status.HorizontalAlignment = HorizontalAlignment.Center;
        avatar.Children.Add(status);

        var bars = new StackPanel { Spacing = 6, Margin = new Thickness(6, 8, 6, 4) };
        bars.Children.Add(new TextBlock { Text = Loc.T("Голод"), FontSize = 11, Opacity = 0.7 }); bars.Children.Add(hunger);
        bars.Children.Add(new TextBlock { Text = Loc.T("Привязанность"), FontSize = 11, Opacity = 0.7 }); bars.Children.Add(love);

        var grid = new UniformGrid { Columns = 3 };
        foreach (var title in new[] { "Новый год", "Лёд и снег", "Уточка" })
            if (Settings.Options.FirstOrDefault(o => o.TitleRu == title) is { } opt)
                grid.Children.Add(Tile(opt));

        var actions = new StackPanel { Spacing = 0, Margin = new Thickness(0, 4, 0, 0) };
        actions.Children.Add(Row("⚙", Loc.T("Настройки"), Ui.OpenClassic));
        actions.Children.Add(Row("⟳", Loc.T("Проверить обновления"), () => _ = Updater.CheckAndApplyAsync()));
        actions.Children.Add(Row("🛠", Loc.T("Проверить файлы"), () => _ = Updater.RepairAsync()));
        actions.Children.Add(Row("⚠", Loc.T("Сообщить о проблеме"), Reporter.Manual));
        actions.Children.Add(Row("✨", Loc.T("Мастер настройки"), Wizard.ShowAgain));

        var body = new StackPanel { Spacing = 8 };
        body.Children.Add(avatar); body.Children.Add(bars); body.Children.Add(grid); body.Children.Add(actions);
        body.Children.Add(new TextBlock { Text = Loc.T("Недавние"), FontSize = 15, FontWeight = FontWeight.SemiBold, Margin = new Thickness(6, 10, 0, 0) });
        body.Children.Add(recent);

        card = new Border
        {
            Padding = new Thickness(14), CornerRadius = new CornerRadius(10),
            Background = Ui.CardBg(235), BorderBrush = Ui.CardBorder, BorderThickness = new Thickness(1),
            Child = new ScrollViewer { Content = body },
        };
        Content = Ui.Scaled(card, out box);
        Width = W * Ui.Scale;
        if (Application.Current is { } app) app.ActualThemeVariantChanged += (_, _) => { card.Background = Ui.CardBg(235); card.BorderBrush = Ui.CardBorder; foreach (var (t, o) in tiles) Paint(t, o); };

        Settings.Changed += () => { foreach (var (t, o) in tiles) Paint(t, o); Width = W * Ui.Scale; Ui.ApplyScale(box); };
        timer.Tick += (_, _) => OnTick();
        timer.Start();
    }

    static IBrush Hover => Ui.HoverBrush;

    Border Row(string glyph, string text, Action click)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        line.Children.Add(new TextBlock { Text = glyph, FontSize = 16, Width = 24, VerticalAlignment = VerticalAlignment.Center });
        line.Children.Add(new TextBlock { Text = text, FontSize = 14, VerticalAlignment = VerticalAlignment.Center });
        var b = new Border { Padding = new Thickness(8, 9), CornerRadius = new CornerRadius(6), Background = Brushes.Transparent, Child = line, Cursor = new Cursor(StandardCursorType.Hand) };
        b.PointerEntered += (_, _) => b.Background = Hover;
        b.PointerExited += (_, _) => b.Background = Brushes.Transparent;
        b.PointerPressed += (_, e) => { if (e.GetCurrentPoint(b).Properties.IsLeftButtonPressed) click(); };
        return b;
    }

    Border Tile(Opt o)
    {
        var b = new Border
        {
            Margin = new Thickness(3), Padding = new Thickness(8), Height = 64, CornerRadius = new CornerRadius(8),
            Cursor = new Cursor(StandardCursorType.Hand),
            Child = new StackPanel { Spacing = 2, Children = { new TextBlock { Text = o.Glyph, FontSize = 18 }, new TextBlock { Text = o.Title, FontSize = 11, TextWrapping = TextWrapping.Wrap } } },
        };
        ToolTip.SetTip(b, o.Hint);
        b.PointerPressed += (_, e) => { if (e.GetCurrentPoint(b).Properties.IsLeftButtonPressed) o.Set(!o.Get()); };
        tiles.Add((b, o));
        Paint(b, o);
        return b;
    }

    static void Paint(Border b, Opt o) => b.Background = new SolidColorBrush(o.Get() ? Color.FromRgb(217, 119, 87) : Ui.TileOff);

    void Refresh()
    {
        lastRefresh = DateTime.UtcNow;
        hunger.Value = Math.Clamp(Stats.Hunger * 100, 0, 100);
        love.Value = Math.Clamp(Stats.Attachment, 0, 100);
        status.Text = (GameMode.PetInside ? Loc.T("Дома") : Loc.T("На панели задач")) + (Stats.Hunger >= 1 ? Loc.T(" · хочет есть") : "");
        recent.Children.Clear();
        if (Activity.Items.Count == 0) recent.Children.Add(new TextBlock { Text = Loc.T("Пока ничего не происходило"), Opacity = 0.6, Margin = new Thickness(6, 0) });
        foreach (var (t, text) in Activity.Items.Take(4))
            recent.Children.Add(new StackPanel
            {
                Margin = new Thickness(6, 0),
                Children = { new TextBlock { Text = text, FontSize = 13, TextWrapping = TextWrapping.Wrap }, new TextBlock { Text = Activity.Ago(t), FontSize = 11, Opacity = 0.55 } },
            });
        foreach (var (tl, o) in tiles) Paint(tl, o);
    }

    void OnTick()
    {
        PixelRect r = default;
        bool want = Settings.D.StartPanel && !Director.Active && StartMenu.TryGet(out r);
        if (want)
        {
            lastSeen = DateTime.UtcNow;
            if (!IsVisible)
            {
                Refresh(); Place(r);
                Show();
                hwnd = TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
                Win.MakeToolWindow(hwnd);   // NOACTIVATE: clicking the panel must not close the Start menu
            }
            Place(r);
        }
        else if (IsVisible && (DateTime.UtcNow - lastSeen).TotalMilliseconds > 350) Hide();
        if (IsVisible && (DateTime.UtcNow - lastRefresh).TotalSeconds >= 1) Refresh();
    }

    void Place(PixelRect r)
    {
        double s = RenderScaling;
        Height = Math.Clamp(r.Height / s, 420, 900);
        int x = (int)(r.X - (W * Ui.Scale + 12) * s);
        var scr = Screens.Primary;
        if (scr != null && x < scr.Bounds.X) x = r.Right + (int)(12 * s);   // no room on the left: put it on the right
        Position = new PixelPoint(x, r.Y);
    }
}
