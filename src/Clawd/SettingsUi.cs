using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace Clawd;

static class Ui
{
    static SettingsWindow? classic;
    static FlyoutWindow? flyout;

    public static void OpenClassic()
    {
        if (classic == null || !classic.IsVisible) { classic = new SettingsWindow(); classic.Show(); }
        else classic.Activate();
    }

    public static void ToggleFlyout() { flyout ??= new FlyoutWindow(); flyout.Toggle(); }

    public static (double groundPx, PixelRect b) Taskbar(Screens screens)
    {
        var scr = screens.Primary!;
        var b = scr.Bounds;
        double ground = scr.WorkingArea.Bottom;
        if (Win.TryGetTaskbar(out var tb) && tb.Width > tb.Height && tb.Y > b.Y + b.Height / 2) ground = tb.Y;
        return (ground, b);
    }
}

/// <summary>The classic window: every switch as a checkbox, presets, updates and file repair.</summary>
class SettingsWindow : Window
{
    readonly List<(CheckBox cb, Opt o)> boxes = new();
    readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, Opacity = 0.8 };

    public SettingsWindow()
    {
        Title = "Clawd: настройки";
        Width = 440; SizeToContent = SizeToContent.Height; CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var s = new StackPanel { Margin = new Thickness(20), Spacing = 6 };
        s.Children.Add(new TextBlock { Text = "Настройки", FontSize = 22, FontWeight = FontWeight.SemiBold });
        s.Children.Add(new TextBlock { Text = "Версия " + Updater.CurrentVersion, Opacity = 0.6, Margin = new Thickness(0, 0, 0, 8) });

        foreach (var o in Settings.Options)
        {
            var cb = new CheckBox { Content = o.Title, IsChecked = o.Get() };
            cb.IsCheckedChanged += (_, _) => { if (cb.IsChecked != o.Get()) o.Set(cb.IsChecked == true); };
            boxes.Add((cb, o));
            s.Children.Add(cb);
            s.Children.Add(new TextBlock { Text = o.Hint, Opacity = 0.55, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(28, -4, 0, 6) });
        }

        var min = new Button { Content = "Только бегает: выключить всё необязательное", HorizontalAlignment = HorizontalAlignment.Stretch };
        min.Click += (_, _) => { Settings.Minimal(); foreach (var (cb, o) in boxes) cb.IsChecked = o.Get(); };
        s.Children.Add(min);

        s.Children.Add(new Separator { Margin = new Thickness(0, 10) });
        s.Children.Add(new TextBlock { Text = "Обновления", FontSize = 16, FontWeight = FontWeight.SemiBold });
        var auto = new CheckBox { Content = "Обновлять автоматически", IsChecked = Settings.D.AutoUpdate };
        auto.IsCheckedChanged += (_, _) => { Settings.D.AutoUpdate = auto.IsChecked == true; Settings.Save(); };
        s.Children.Add(auto);
        var mode = new ComboBox
        {
            ItemsSource = new[] { "Частичное: только изменившиеся файлы", "Полное: все файлы (личные данные не трогает)" },
            SelectedIndex = Settings.D.UpdateMode == "full" ? 1 : 0, HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        mode.SelectionChanged += (_, _) => { Settings.D.UpdateMode = mode.SelectedIndex == 1 ? "full" : "partial"; Settings.Save(); };
        s.Children.Add(mode);
        var beta = new CheckBox { Content = "Получать бета-версии (-beta и X.Y.5)", IsChecked = Settings.D.BetaChannel };
        beta.IsCheckedChanged += (_, _) => { Settings.D.BetaChannel = beta.IsChecked == true; Settings.Save(); };
        s.Children.Add(beta);

        status.Text = Updater.Status;
        s.Children.Add(status);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var check = new Button { Content = "Проверить обновления" }; check.Click += (_, _) => _ = Updater.CheckAndApplyAsync();
        var repair = new Button { Content = "Проверить файлы" }; repair.Click += (_, _) => _ = Updater.RepairAsync();
        var restart = new Button { Content = "Перезапустить" }; restart.Click += (_, _) => Updater.Restart();
        row.Children.Add(check); row.Children.Add(repair); row.Children.Add(restart);
        s.Children.Add(row);

        s.Children.Add(new Separator { Margin = new Thickness(0, 10) });
        s.Children.Add(new TextBlock { Text = "Отчёты об ошибках", FontSize = 16, FontWeight = FontWeight.SemiBold });
        var rep = new ComboBox
        {
            ItemsSource = new[] { "Не отправлять", "Спрашивать, прежде чем открыть отчёт на GitHub", "Отправлять автоматически (нужен ReportEndpoint)" },
            SelectedIndex = Settings.D.ReportMode == "auto" ? 2 : Settings.D.ReportMode == "ask" ? 1 : 0, HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        rep.SelectionChanged += (_, _) => { Settings.D.ReportMode = rep.SelectedIndex == 2 ? "auto" : rep.SelectedIndex == 1 ? "ask" : "off"; Settings.Save(); };
        s.Children.Add(rep);
        var more = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var report = new Button { Content = "Сообщить о проблеме…" }; report.Click += (_, _) => Reporter.Manual();
        var wiz = new Button { Content = "Мастер настройки…" }; wiz.Click += (_, _) => Wizard.ShowAgain();
        more.Children.Add(report); more.Children.Add(wiz);
        s.Children.Add(more);
        Content = new ScrollViewer { Content = s };

        void OnStatus() => status.Text = Updater.Status;
        Updater.StatusChanged += OnStatus;
        Closed += (_, _) => Updater.StatusChanged -= OnStatus;
    }
}

/// <summary>Quick-settings flyout in the style of the Windows phone panel: tiles, a status line, buttons.</summary>
class FlyoutWindow : Window
{
    const double W = 340, H = 480;
    readonly List<(Border tile, Opt o)> tiles = new();
    readonly TextBlock status = new() { Opacity = 0.7, FontSize = 12, TextWrapping = TextWrapping.Wrap };
    DateTime hiddenAt = DateTime.MinValue;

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

        var all = new Button { Content = "Все настройки…" }; all.Click += (_, _) => { Hide(); Ui.OpenClassic(); };
        var upd = new Button { Content = "Обновления" }; upd.Click += (_, _) => _ = Updater.CheckAndApplyAsync();
        var min = new Button { Content = "Только бегает" }; min.Click += (_, _) => Settings.Minimal();
        var restart = new Button { Content = "Перезапустить" }; restart.Click += (_, _) => Updater.Restart();
        var buttons = new WrapPanel();
        foreach (var b in new[] { all, upd, min, restart }) { b.Margin = new Thickness(0, 0, 6, 6); buttons.Children.Add(b); }

        var body = new StackPanel { Spacing = 10 };
        body.Children.Add(head); body.Children.Add(grid); body.Children.Add(status); body.Children.Add(buttons);

        Content = new Border
        {
            Margin = new Thickness(6), Padding = new Thickness(14), CornerRadius = new CornerRadius(14),
            Background = new SolidColorBrush(Color.FromArgb(240, 30, 30, 36)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)), BorderThickness = new Thickness(1),
            Child = body,
        };

        Deactivated += (_, _) => { if (IsVisible) { hiddenAt = DateTime.UtcNow; Hide(); } };
        Settings.Changed += RepaintAll;
        Updater.StatusChanged += RefreshStatus;
    }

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
        b.PointerPressed += (_, _) => o.Set(!o.Get());
        tiles.Add((b, o));
        Paint(b, o);
        return b;
    }

    static void Paint(Border b, Opt o) => b.Background = new SolidColorBrush(o.Get() ? Color.FromRgb(217, 119, 87) : Color.FromRgb(58, 58, 66));
    void RepaintAll() { foreach (var (t, o) in tiles) Paint(t, o); }
    void RefreshStatus() => status.Text = Updater.Status;

    public void Toggle()
    {
        if (IsVisible) { Hide(); return; }
        if ((DateTime.UtcNow - hiddenAt).TotalMilliseconds < 300) return;   // the click that just closed it
        RepaintAll(); RefreshStatus(); Place();
        Show(); Place(); Activate();
    }

    void Place()
    {
        if (Screens.Primary == null) return;
        var (ground, b) = Ui.Taskbar(Screens);
        double s = RenderScaling;
        Position = new PixelPoint((int)(b.Right - (W + 8) * s), (int)(ground - (H + 8) * s));
    }
}

/// <summary>The small tab at the right edge of the screen that opens the flyout.</summary>
class FlyoutHandle : Window
{
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    IntPtr hwnd = IntPtr.Zero;

    public FlyoutHandle()
    {
        Width = 18; Height = 64; CanResize = false;
        SystemDecorations = SystemDecorations.None;
        Background = Brushes.Transparent;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        Topmost = true; ShowInTaskbar = false; ShowActivated = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        var tab = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(215, 217, 119, 87)), CornerRadius = new CornerRadius(9, 0, 0, 9),
            Cursor = new Cursor(StandardCursorType.Hand),
            Child = new TextBlock { Text = "‹", FontSize = 22, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        tab.PointerPressed += (_, _) => Ui.ToggleFlyout();
        Content = tab;
        timer.Tick += (_, _) => OnTick();
        timer.Start();
    }

    void OnTick()
    {
        if (!Settings.D.Panel || Screens.Primary == null) { if (IsVisible) Hide(); return; }
        if (!IsVisible)
        {
            Show();
            hwnd = TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
            Win.MakeToolWindow(hwnd);
        }
        var (ground, b) = Ui.Taskbar(Screens);
        double s = RenderScaling;
        Position = new PixelPoint((int)(b.Right - 18 * s), (int)(ground - 90 * s));
        Win.Raise(hwnd);
    }
}
