using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;

namespace Clawd;

/// <summary>
/// A widget hosted by the island. Third-party integrations can register their own
/// widgets during application startup; widgets own their content and optional lifecycle.
/// </summary>
public abstract class IslandModule
{
    public abstract string Id { get; }
    public abstract string Title { get; }
    public abstract string Glyph { get; }
    public virtual bool Available => true;
    public virtual string? Peek => null;
    /// <summary>Optional 24x24 vector icon (SVG path data) for the switcher; without it the Glyph text is drawn.</summary>
    public virtual string? Icon => null;
    public abstract Control BuildPanel();
    public virtual void Tick() { }
    public virtual void OnOpening() { }

    public event Action<string>? Notice;
    protected void Say(string text) => Notice?.Invoke(text);
}

public static class IslandModules
{
    static readonly List<IslandModule> modules = new()
    {
        new MediaModule(), new SnapModule(), new TimerModule()
    };

    public static IReadOnlyList<IslandModule> All => modules;
    static IslandModules()
    {
        foreach (var module in modules) module.Notice += text => Notice?.Invoke(text);
    }
    static IEnumerable<string> Ids => Settings.D.IslandModules.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>Register an app widget before the island window is created.</summary>
    public static bool Register(IslandModule module)
    {
        if (module == null || string.IsNullOrWhiteSpace(module.Id) ||
            modules.Any(m => string.Equals(m.Id, module.Id, StringComparison.OrdinalIgnoreCase)))
            return false;
        modules.Add(module);
        module.Notice += text => Notice?.Invoke(text);
        Changed?.Invoke();
        return true;
    }

    public static event Action? Changed;
    public static event Action? SelectionChanged;
    public static event Action<string>? Notice;

    public static bool IsOn(string id) => Ids.Contains(id, StringComparer.OrdinalIgnoreCase);
    public static IslandModule? Find(string? id) => modules.FirstOrDefault(m => m.Id == id && m.Available);

    public static IslandModule? Active
    {
        get
        {
            var selected = Find(Settings.D.ActiveIslandWidget);
            return selected != null && IsOn(selected.Id) ? selected : Enabled.FirstOrDefault();
        }
    }

    public static void Select(string id)
    {
        var m = Find(id);
        if (m == null || !IsOn(id)) return;
        Settings.D.ActiveIslandWidget = id;
        Settings.Save();
        SelectionChanged?.Invoke();
    }

    public static void SetOn(string id, bool on)
    {
        var ids = Ids.ToList();
        ids.RemoveAll(x => string.Equals(x, id, StringComparison.OrdinalIgnoreCase));
        if (on) ids.Add(id);
        Settings.D.IslandModules = string.Join(',', modules.Select(m => m.Id).Where(x => ids.Contains(x, StringComparer.OrdinalIgnoreCase)));
        if (!on && Settings.D.ActiveIslandWidget == id)
            Settings.D.ActiveIslandWidget = modules.FirstOrDefault(m => m.Id != id && m.Available && ids.Contains(m.Id))?.Id ?? "";
        Settings.Save();
    }

    public static IEnumerable<IslandModule> Enabled =>
        Ids.Select(id => Find(id)).Where(m => m != null).Select(m => m!);
}

/// <summary>The island: deep matte black like the Dynamic Island. No outline, no grey, big soft corners, a real shadow.</summary>
class IslandWindow : Window
{
    enum St { Capsule, Peek, Open }

    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly Border pill = new() { ClipToBounds = true };   // the black body (clips its content to the round shape)
    readonly Border shell = new();                         // around it: the shadow and the hover grow have room inside the window
    readonly Border dot = new() { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = new SolidColorBrush(Color.FromRgb(217, 119, 87)), VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock label = new() { FontSize = 11, Foreground = Brushes.White, Opacity = 0.9, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    readonly StackPanel row = new() { Orientation = Orientation.Horizontal, Spacing = 7, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    St st = St.Capsule, shown = St.Capsule;
    IntPtr hwnd = IntPtr.Zero;
    bool hover, pulled;
    Point? press;
    string? notice;
    DateTime noticeUntil = DateTime.MinValue, closedAt = DateTime.MinValue;
    Control? openContent;
    string openKey = "";

    static bool ShouldShow => Settings.D.Panel && Settings.D.HandleStyle != "line";

    public IslandWindow()
    {
        CanResize = false;
        SystemDecorations = SystemDecorations.None;
        Background = Brushes.Transparent;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        Topmost = true; ShowInTaskbar = false; ShowActivated = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Width = 96; Height = 28;
        RequestedThemeVariant = ThemeVariant.Dark;   // always black, whatever the app theme is
        Styles.Add(IslandStyle.Build());

        row.Children.Add(dot); row.Children.Add(label);
        pill.Child = row;
        pill.Cursor = new Cursor(StandardCursorType.Hand);
        shell.Child = pill;
        shell.BoxShadow = IslandStyle.Shadow;
        shell.RenderTransform = IslandStyle.Scale(1);
        shell.Transitions = new Transitions { new TransformOperationsTransition { Property = RenderTransformProperty, Duration = TimeSpan.FromMilliseconds(360), Easing = new CubicEaseOut() } };
        Content = shell;

        // it reacts to the cursor like something alive: a soft, slow grow
        pill.PointerEntered += (_, _) => shell.RenderTransform = IslandStyle.Scale(st == St.Open ? 1.008 : 1.035);
        pill.PointerExited += (_, _) => shell.RenderTransform = IslandStyle.Scale(1);

        pill.PointerEntered += (_, _) =>
        {
            if (st == St.Open) return;
            hover = true;
            foreach (var m in IslandModules.Enabled) m.OnOpening();
            if (st == St.Capsule) st = St.Peek;
            Apply();
        };
        pill.PointerExited += (_, _) =>
        {
            hover = false;
            if (st == St.Peek && press == null && notice == null) { st = St.Capsule; Apply(); }
        };
        pill.PointerPressed += (_, e) =>
        {
            if (st == St.Open || !e.GetCurrentPoint(pill).Properties.IsLeftButtonPressed) return;
            press = e.GetPosition(this); pulled = false;
            e.Pointer.Capture(pill);
        };
        pill.PointerMoved += (_, e) =>
        {
            if (press == null || pulled || st == St.Open) return;
            if ((e.GetPosition(this) - press.Value).Y > 12) { pulled = true; OpenIsland(); }
        };
        pill.PointerReleased += (_, e) =>
        {
            if (press == null) return;
            bool wasPulled = pulled;
            press = null; pulled = false;
            e.Pointer.Capture(null);
            if (!wasPulled) OpenIsland();
        };
        pill.PointerCaptureLost += (_, _) => { press = null; pulled = false; };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Collapse(); };
        Deactivated += (_, _) => Collapse();

        IslandModules.Notice += OnNotice;
        IslandModules.SelectionChanged += () => Dispatcher.UIThread.Post(() =>
        {
            openContent = null;
            if (st != St.Open) OpenIsland(); else Apply();
        });
        IslandModules.Changed += () => Dispatcher.UIThread.Post(() => { openContent = null; Apply(); });
        LinuxSnap.WorkAreaAt = (x, y) => { var sc = Screens.ScreenFromPoint(new PixelPoint(x, y)); if (sc == null) return null; var a = sc.WorkingArea; return (a.X, a.Y, a.Width, a.Height); };
        // not "openContent = null" here: every saved setting (a new timer...) used to rebuild the open panel and drop the typing; ApplyOpen rebuilds when the key changes
        Settings.Changed += () => Dispatcher.UIThread.Post(Apply);
        timer.Tick += (_, _) => OnTick();
        timer.Start();
        Dispatcher.UIThread.Post(Apply);
    }

    void OnNotice(string text)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (!ShouldShow || st == St.Open) return;
            notice = text; noticeUntil = DateTime.UtcNow.AddSeconds(5);
            st = St.Peek; Apply();
        });
    }

    void OnTick()
    {
        if (!ShouldShow) { Apply(); return; }
        foreach (var m in IslandModules.Enabled) m.Tick();
        if (notice != null && DateTime.UtcNow > noticeUntil) { notice = null; if (st == St.Peek && !hover) st = St.Capsule; }
        Apply();
    }

    void OpenIsland()
    {
        if (st == St.Open || (DateTime.UtcNow - closedAt).TotalMilliseconds < 300) return;
        foreach (var m in IslandModules.Enabled) m.OnOpening();
        st = St.Open; notice = null;
        Win.SetNoActivate(hwnd, false);
        Apply();
        Activate();
    }

    void Collapse()
    {
        if (st != St.Open) return;
        st = St.Capsule; hover = false; closedAt = DateTime.UtcNow;
        Win.SetNoActivate(hwnd, true);
        Apply();
    }

    void Apply()
    {
        if (!ShouldShow || Screens.Primary == null) { if (IsVisible) { Hide(); st = St.Capsule; } return; }
        if (!IsVisible)
        {
            Show();
            hwnd = TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
            Win.MakeToolWindow(hwnd);
        }
        var (_, b) = Ui.Taskbar(Screens);
        double s = RenderScaling, sc = Ui.Scale;
        if (st == St.Open) ApplyOpen(b, s, sc); else ApplySmall(b, s, sc);
        Win.Raise(hwnd);
        if (st != shown) { shown = st; Pop(); }
    }

    void Shape(double radius) => pill.CornerRadius = shell.CornerRadius = new CornerRadius(radius);

    /// <summary>A change of state (capsule, hover, open) fades and grows in smoothly instead of jumping.</summary>
    void Pop()
    {
        var a = new Animation
        {
            Duration = TimeSpan.FromMilliseconds(360), Easing = new CubicEaseOut(),
            Children =
            {
                new KeyFrame { Cue = new Cue(0), Setters = { new Setter(OpacityProperty, 0.5), new Setter(RenderTransformProperty, IslandStyle.Scale(0.94)) } },
                new KeyFrame { Cue = new Cue(1), Setters = { new Setter(OpacityProperty, 1.0), new Setter(RenderTransformProperty, IslandStyle.Scale(hover ? 1.035 : 1)) } },
            },
        };
        _ = a.RunAsync(shell);
    }

    void ApplySmall(PixelRect b, double s, double sc)
    {
        SizeToContent = SizeToContent.Manual;
        bool peek = st == St.Peek;
        var active = IslandModules.Active;
        string? text = peek ? (notice ?? active?.Peek ?? active?.Title ?? Loc.T("Виджеты")) : active?.Glyph;
        label.Text = text ?? ""; label.IsVisible = text != null;
        label.FontSize = 11 * sc;
        double w = (peek ? Math.Clamp(56 + (text?.Length ?? 8) * 7, 150, 340) : 96) * sc, h = (peek ? 34 : 30) * sc;
        label.MaxWidth = Math.Max(10, w - 34 * sc);
        dot.Width = dot.Height = 8 * sc; dot.CornerRadius = new CornerRadius(4 * sc); row.Spacing = 7 * sc;
        double m = 10 * sc;   // transparent room around the body for the shadow and the hover grow
        pill.Padding = new Thickness(0);
        Shape(h / 2);
        pill.Background = IslandStyle.Surface(); pill.BorderThickness = new Thickness(0);   // no outline, no grey
        pill.Child = row;
        shell.Margin = new Thickness(m);
        Width = w + 2 * m; Height = h + 2 * m;
        Position = new PixelPoint((int)(b.X + (b.Width - (w + 2 * m) * s) / 2), (int)(b.Y + (12 * sc - m) * s));
    }

    void ApplyOpen(PixelRect b, double s, double sc)
    {
        string key = string.Join(',', IslandModules.Enabled.Select(m => m.Id)) + "|" + Settings.D.ActiveIslandWidget + "|" + Settings.D.UiScale + "|" + Settings.D.Language;
        if (openContent == null || key != openKey) { BuildOpen(); openKey = key; }
        double m = 10 * sc;
        Shape(30 * sc);
        pill.Background = IslandStyle.Surface(); pill.BorderThickness = new Thickness(0);
        pill.Child = openContent;
        shell.Margin = new Thickness(m);
        double available = Math.Max(280, b.Width / s - 24 * sc);
        double w = Math.Min(440 * sc, available);
        Width = w + 2 * m; SizeToContent = SizeToContent.Height;
        Position = new PixelPoint((int)(b.X + (b.Width - (w + 2 * m) * s) / 2), (int)(b.Y + (12 * sc - m) * s));
    }

    void BuildOpen()
    {
        var active = IslandModules.Active;
        var stack = new StackPanel { Spacing = 16 };

        var gear = new GlassButton(IslandStyle.IconTune, 30); gear.Clicked += () => { Collapse(); Ui.ToggleFlyout(FlyoutAnchor.TopCenter); };
        ToolTip.SetTip(gear, Loc.T("Быстрые настройки"));
        var close = new GlassButton(IslandStyle.IconClose, 30); close.Clicked += Collapse;
        ToolTip.SetTip(close, Loc.T("Свернуть"));
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        actions.Children.Add(gear); actions.Children.Add(close);
        var head = new DockPanel();
        DockPanel.SetDock(actions, Dock.Right);
        head.Children.Add(actions);
        head.Children.Add(new StackPanel
        {
            Spacing = 1, VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = "Clawd", FontSize = 16, FontWeight = FontWeight.SemiBold },
                new TextBlock { Text = active?.Title ?? Loc.T("Виджеты"), FontSize = 11, Opacity = 0.5 },
            },
        });
        stack.Children.Add(head);

        // the widget sits straight on the black body: no grey card, no outline
        if (active != null) stack.Children.Add(active.BuildPanel());
        else stack.Children.Add(new TextBlock { Text = Loc.T("Включи виджет в настройках «Ручка и остров»."), TextWrapping = TextWrapping.Wrap, Opacity = 0.7 });

        // no visible scroll bar (it ate the right edge); the wheel still scrolls if the content is tall
        var scroll = new ScrollViewer { MaxHeight = 560, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, Content = stack };
        var inner = new ContentControl { Padding = new Thickness(24, 20, 24, 24), Content = scroll, Foreground = Brushes.White, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
        openContent = Ui.Scaled(inner, out _);
    }
}

/// <summary>
/// The widget switcher on the right edge: a black glass capsule with a round handle. The handle opens a list of
/// round buttons; choosing one changes the widget shown in the island.
/// </summary>
class IslandSwitcherWindow : Window
{
    readonly Border shell = new();
    readonly Border pill = new() { ClipToBounds = true };
    readonly StackPanel items = new() { Spacing = 8 };
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    IntPtr hwnd = IntPtr.Zero;
    bool expanded;

    public IslandSwitcherWindow()
    {
        CanResize = false;
        SystemDecorations = SystemDecorations.None;
        Background = Brushes.Transparent;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        Topmost = true; ShowInTaskbar = false; ShowActivated = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        RequestedThemeVariant = ThemeVariant.Dark;
        Styles.Add(IslandStyle.Build());

        var handle = new GlassButton(IslandStyle.IconApps, 40);
        handle.Clicked += Toggle;
        var column = new StackPanel { Spacing = 8, Children = { handle, items } };
        pill.Child = column;
        pill.Padding = new Thickness(8);
        pill.Background = IslandStyle.Surface();
        pill.BorderThickness = new Thickness(0);
        shell.Child = pill;
        shell.BoxShadow = IslandStyle.Shadow;
        Content = shell;

        KeyDown += (_, e) => { if (e.Key == Key.Escape && expanded) SetExpanded(false); };
        Deactivated += (_, _) => { if (expanded) SetExpanded(false); };   // works because the window is activated while the list is open
        // every saved setting and every selection rebuilds the list: the right widgets, the right highlight
        Settings.Changed += () => Dispatcher.UIThread.Post(Rebuild);
        IslandModules.Changed += () => Dispatcher.UIThread.Post(Rebuild);
        IslandModules.SelectionChanged += () => Dispatcher.UIThread.Post(Rebuild);
        Rebuild();
        timer.Tick += (_, _) => Apply();
        timer.Start();
        Dispatcher.UIThread.Post(Apply);
    }

    void SetExpanded(bool on)
    {
        expanded = on;
        Win.SetNoActivate(hwnd, !on);   // while the list is open the window may take focus (Esc, click away)
        Apply();
        if (on) Activate();
    }

    void Toggle() => SetExpanded(!expanded);

    void Rebuild()
    {
        items.Children.Clear();
        var active = IslandModules.Active;
        foreach (var module in IslandModules.Enabled)
        {
            var id = module.Id;
            var button = new GlassButton(module.Icon, 40, text: module.Glyph) { Active = module == active };
            ToolTip.SetTip(button, module.Title);
            button.Clicked += () => { IslandModules.Select(id); SetExpanded(false); };
            items.Children.Add(button);
        }
        Apply();
    }

    void Apply()
    {
        bool show = Settings.D.Panel && Settings.D.HandleStyle != "line" && Screens.Primary != null;
        if (!show) { if (IsVisible) Hide(); return; }
        if (!IsVisible)
        {
            Show();
            hwnd = TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
            Win.MakeToolWindow(hwnd);
        }
        items.IsVisible = expanded;
        var (_, work) = Ui.Taskbar(Screens);
        double scale = RenderScaling, ui = Ui.Scale, m = 10 * ui;
        int n = items.Children.Count;
        double bodyW = 56 * ui, bodyH = (expanded ? 56 + n * 48 : 56) * ui;   // handle 40 + padding 16, each item 40 + spacing 8
        pill.CornerRadius = shell.CornerRadius = new CornerRadius(Math.Min(bodyW, bodyH) / 2 > 28 * ui ? 28 * ui : bodyW / 2);
        shell.Margin = new Thickness(m);
        Width = bodyW + 2 * m; Height = bodyH + 2 * m;
        // DIP * scale = pixels (the old formula mixed them and drifted down on 150% / 200% screens)
        double hPx = Height * scale;
        Position = new PixelPoint(
            (int)(work.Right - Width * scale - 2 * ui * scale),
            (int)(work.Y + Math.Max(60 * scale, (work.Height - hPx) / 2)));
        Win.Raise(hwnd);
    }
}
