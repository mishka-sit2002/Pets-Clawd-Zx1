using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;

namespace Clawd;

static class Ui
{
    static SettingsWindow? classic;
    static FlyoutWindow? flyout;

    // ---- look: size and theme
    /// <summary>Interface size: 4 steps, like the GUI scale in Minecraft (everything, spacing included, is scaled together).</summary>
    public static double Scale => Settings.D.UiScale switch { "tiny" => 0.75, "small" => 0.9, "large" => 1.15, _ => 1.0 };
    public static Control Scaled(Control c, out LayoutTransformControl box)
    {
        box = new LayoutTransformControl { LayoutTransform = new ScaleTransform(Scale, Scale), Child = c };
        return box;
    }
    public static void ApplyScale(LayoutTransformControl box) => box.LayoutTransform = new ScaleTransform(Scale, Scale);

    public static ThemeVariant Variant => Settings.D.UiTheme == "light" ? ThemeVariant.Light : Settings.D.UiTheme == "system" ? ThemeVariant.Default : ThemeVariant.Dark;
    public static void ApplyTheme() { if (Application.Current is { } a) a.RequestedThemeVariant = Variant; }
    public static bool Light => Application.Current?.ActualThemeVariant == ThemeVariant.Light;
    public static IBrush CardBg(byte alpha) => new SolidColorBrush(Light ? Color.FromArgb(alpha, 247, 247, 250) : Color.FromArgb(alpha, 30, 30, 36));
    public static IBrush CardBorder => new SolidColorBrush(Light ? Color.FromArgb(70, 0, 0, 0) : Color.FromArgb(60, 255, 255, 255));
    public static IBrush HoverBrush => new SolidColorBrush(Light ? Color.FromArgb(30, 0, 0, 0) : Color.FromArgb(40, 255, 255, 255));
    public static Color TileOff => Light ? Color.FromRgb(224, 224, 230) : Color.FromRgb(58, 58, 66);

    public static void OpenClassic()
    {
        if (classic == null || !classic.IsVisible) { classic = new SettingsWindow(); classic.Show(); }
        else classic.Activate();
    }

    public static FlyoutAnchor DefaultAnchor => Settings.D.Panel && Settings.D.HandleStyle == "island" ? FlyoutAnchor.TopCenter : FlyoutAnchor.BottomRight;
    public static void ToggleFlyout(FlyoutAnchor? a = null) { flyout ??= new FlyoutWindow(); flyout.Toggle(a ?? DefaultAnchor); }
    public static void OpenFlyout(FlyoutAnchor a) { flyout ??= new FlyoutWindow(); if (!flyout.IsVisible) flyout.Toggle(a); }

    public static (double groundPx, PixelRect b) Taskbar(Screens screens)
    {
        var scr = screens.Primary!;
        var b = scr.Bounds;
        double ground = scr.WorkingArea.Bottom;
        if (Win.TryGetTaskbar(out var tb) && tb.Width > tb.Height && tb.Y > b.Y + b.Height / 2) ground = tb.Y;
        return (ground, b);
    }
}


enum FlyoutAnchor { BottomRight, TopCenter }

/// <summary>Quick-settings flyout in the style of the Windows phone panel: tiles, a status line, buttons.</summary>
class FlyoutWindow : Window
{
    const double W = 340, H = 480;
    readonly List<(Border tile, Opt o)> tiles = new();
    readonly TextBlock status = new() { Opacity = 0.7, FontSize = 12, TextWrapping = TextWrapping.Wrap };
    Border card = null!;
    LayoutTransformControl box = null!;
    DateTime hiddenAt = DateTime.MinValue;
    FlyoutAnchor anchor = FlyoutAnchor.BottomRight;

    public FlyoutWindow()
    {
        Width = W; Height = H; CanResize = false;
        SystemDecorations = SystemDecorations.None;
        Background = Brushes.Transparent;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.AcrylicBlur, WindowTransparencyLevel.Transparent };
        Topmost = true; ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.Manual;

        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        head.Children.Add(new TextBlock { Text = "Clawd", FontSize = 20, FontWeight = FontWeight.SemiBold });
        head.Children.Add(new TextBlock { Text = "v" + Updater.CurrentVersion, Opacity = 0.55, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 3) });

        var grid = new UniformGrid { Columns = 2 };
        foreach (var o in Settings.Options) grid.Children.Add(Tile(o));

        var all = new Button { Content = Loc.T("Все настройки…") }; all.Click += (_, _) => { Hide(); Ui.OpenClassic(); };
        var upd = new Button { Content = Loc.T("Обновления") }; upd.Click += (_, _) => _ = Updater.CheckAndApplyAsync();
        var min = new Button { Content = Loc.T("Только бегает") }; min.Click += (_, _) => Settings.Minimal();
        var restart = new Button { Content = Loc.T("Перезапустить") }; restart.Click += (_, _) => Updater.Restart();
        var buttons = new WrapPanel();
        foreach (var b in new[] { all, upd, min, restart }) { b.Margin = new Thickness(0, 0, 6, 6); buttons.Children.Add(b); }

        var body = new StackPanel { Spacing = 10 };
        body.Children.Add(head); body.Children.Add(grid); body.Children.Add(status); body.Children.Add(buttons);

        card = new Border
        {
            Margin = new Thickness(6), Padding = new Thickness(14), CornerRadius = new CornerRadius(14),
            Background = Ui.CardBg(240), BorderBrush = Ui.CardBorder, BorderThickness = new Thickness(1),
            Child = new ScrollViewer { Content = body },
        };
        Content = Ui.Scaled(card, out box);
        ApplyScale();
        if (Application.Current is { } app) app.ActualThemeVariantChanged += (_, _) => { card.Background = Ui.CardBg(240); card.BorderBrush = Ui.CardBorder; RepaintAll(); };
        Settings.Changed += ApplyScale;

        Deactivated += (_, _) => { if (IsVisible) { hiddenAt = DateTime.UtcNow; Hide(); } };
        Settings.Changed += RepaintAll;
        Updater.StatusChanged += RefreshStatus;
    }

    void ApplyScale() { Width = W * Ui.Scale; Height = H * Ui.Scale; Ui.ApplyScale(box); }

    Border Tile(Opt o)
    {
        var b = new Border
        {
            Margin = new Thickness(4), Padding = new Thickness(10), Height = 76, CornerRadius = new CornerRadius(10),
            Cursor = new Cursor(StandardCursorType.Hand),
            Child = new StackPanel
            {
                Spacing = 4,
                Children = { new TextBlock { Text = o.Glyph, FontSize = 22 }, new TextBlock { Text = o.Title, FontSize = 12, TextWrapping = TextWrapping.Wrap } },
            },
        };
        ToolTip.SetTip(b, o.Hint);
        b.PointerPressed += (_, e) => { if (e.GetCurrentPoint(b).Properties.IsLeftButtonPressed) o.Set(!o.Get()); };
        tiles.Add((b, o));
        Paint(b, o);
        return b;
    }

    static void Paint(Border b, Opt o) => b.Background = new SolidColorBrush(o.Get() ? Color.FromRgb(217, 119, 87) : Ui.TileOff);
    void RepaintAll() { foreach (var (t, o) in tiles) Paint(t, o); }
    void RefreshStatus() => status.Text = Updater.Status;

    public void Toggle(FlyoutAnchor a)
    {
        if (IsVisible) { Hide(); return; }
        anchor = a;
        if ((DateTime.UtcNow - hiddenAt).TotalMilliseconds < 300) return;   // the click that just closed it
        RepaintAll(); RefreshStatus(); Place();
        Show(); Place(); Activate();
    }

    void Place()
    {
        if (Screens.Primary == null) return;
        var (ground, b) = Ui.Taskbar(Screens);
        double s = RenderScaling;
        double w = W * Ui.Scale, h = H * Ui.Scale;
        Position = anchor == FlyoutAnchor.TopCenter
            ? new PixelPoint((int)(b.X + (b.Width - w * s) / 2), (int)(b.Y + (8 + 28 * Ui.Scale + 10) * s))   // under the island
            : new PixelPoint((int)(b.Right - (w + 8) * s), (int)(ground - (h + 8) * s));
    }
}

/// <summary>
/// The thin line settings handle at the right edge (Settings.D.HandleStyle == "line"; the "island" style lives in IslandWindow).
/// Click it, or press and pull it to the left, to open the flyout.
/// </summary>
class FlyoutHandle : Window
{
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly Grid root = new() { Background = Brushes.Transparent };   // transparent but hit-testable: a 4 px line would be hard to catch
    readonly Border pill = new() { IsHitTestVisible = false, BorderThickness = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Stretch, CornerRadius = new CornerRadius(3, 0, 0, 3) };
    static readonly IBrush LineIdle = new SolidColorBrush(Color.FromArgb(190, 217, 119, 87));
    static readonly IBrush LineHover = new SolidColorBrush(Color.FromArgb(255, 217, 119, 87));
    IntPtr hwnd = IntPtr.Zero;
    bool hover;
    Point? press;
    bool pulled;

    static double LineLen => Settings.D.HandleLength == "short" ? 64 : Settings.D.HandleLength == "long" ? 260 : 140;

    public FlyoutHandle()
    {
        CanResize = false;
        SystemDecorations = SystemDecorations.None;
        Background = Brushes.Transparent;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        Topmost = true; ShowInTaskbar = false; ShowActivated = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Width = 14; Height = 140;

        root.Children.Add(pill);
        root.Cursor = new Cursor(StandardCursorType.Hand);
        Content = root;

        root.PointerEntered += (_, _) => { hover = true; Apply(); };
        root.PointerExited += (_, _) => { if (press == null) { hover = false; Apply(); } };
        root.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(root).Properties.IsLeftButtonPressed) return;
            press = e.GetPosition(this); pulled = false;
            e.Pointer.Capture(root);   // keep getting the moves when the mouse leaves this small window
        };
        root.PointerMoved += (_, e) =>
        {
            if (press == null || pulled) return;
            var d = e.GetPosition(this) - press.Value;
            if (d.X < -12)   // pulled to the left
            {
                pulled = true;
                Ui.OpenFlyout(FlyoutAnchor.BottomRight);
            }
        };
        root.PointerReleased += (_, e) =>
        {
            e.Pointer.Capture(null);
            bool wasPulled = pulled;
            press = null; pulled = false;
            if (!wasPulled) Ui.ToggleFlyout(FlyoutAnchor.BottomRight);   // a plain click
            hover = root.IsPointerOver; Apply();
        };

        Settings.Changed += () => Dispatcher.UIThread.Post(Apply);
        timer.Tick += (_, _) => Apply();
        timer.Start();
    }

    void Apply()
    {
        if (!Settings.D.Panel || Settings.D.HandleStyle != "line" || Screens.Primary == null) { if (IsVisible) Hide(); return; }   // the island has its own window (IslandWindow)
        if (!IsVisible)
        {
            Show();
            hwnd = TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
            Win.MakeToolWindow(hwnd);
        }
        var (ground, b) = Ui.Taskbar(Screens);
        double s = RenderScaling, sc = Ui.Scale;
        double len = LineLen * sc;
        Width = 14 * sc; Height = len;
        pill.Width = (hover ? 6 : 4) * sc;
        pill.Background = hover ? LineHover : LineIdle;
        Position = new PixelPoint((int)(b.Right - 14 * sc * s), (int)(ground - (len + 24 * sc) * s));   // bottom end 24 px above the taskbar
        Win.Raise(hwnd);
    }
}
