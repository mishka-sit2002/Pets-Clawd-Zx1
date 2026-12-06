using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Clawd;

/// <summary>Window layouts: the window that was active before you opened the island goes into the chosen cell of its screen.</summary>
sealed class SnapModule : IslandModule
{
    public override string Id => "snap";
    public override string Title => Loc.T("Раскладка окон");
    public override string Glyph => "▦";
    public override string? Icon => IslandStyle.IconGrid;
    public override bool Available => OperatingSystem.IsWindows() || LinuxSnap.Supported;   // Windows, or Linux on X11 (not pure Wayland)

    IntPtr target = IntPtr.Zero;
    TextBlock? hint;

    // tip, x, y, w, h: parts of the screen's work area
    static (string tip, double x, double y, double w, double h)[] Layouts => new (string tip, double x, double y, double w, double h)[]   // a property: translated when read
    {
        (Loc.T("Левая половина"), 0, 0, .5, 1), (Loc.T("Правая половина"), .5, 0, .5, 1), (Loc.T("Верхняя половина"), 0, 0, 1, .5), (Loc.T("Нижняя половина"), 0, .5, 1, .5),
        (Loc.T("Левая треть"), 0, 0, 1 / 3.0, 1), (Loc.T("Средняя треть"), 1 / 3.0, 0, 1 / 3.0, 1), (Loc.T("Правая треть"), 2 / 3.0, 0, 1 / 3.0, 1),
        (Loc.T("Левые 2/3"), 0, 0, 2 / 3.0, 1), (Loc.T("Правые 2/3"), 1 / 3.0, 0, 2 / 3.0, 1),
        (Loc.T("Левый верхний угол"), 0, 0, .5, .5), (Loc.T("Правый верхний угол"), .5, 0, .5, .5), (Loc.T("Левый нижний угол"), 0, .5, .5, .5), (Loc.T("Правый нижний угол"), .5, .5, .5, .5),
        (Loc.T("По центру"), .15, .1, .7, .8),
    };

    public override void OnOpening() =>
        target = OperatingSystem.IsWindows() ? WindowSnap.TargetNow() : LinuxSnap.TargetNow();

    public override Control BuildPanel()
    {
        var wrap = new WrapPanel();
        foreach (var l in Layouts) wrap.Children.Add(Cell(l.tip, l.x, l.y, l.w, l.h, false));
        wrap.Children.Add(Cell(Loc.T("На весь экран"), 0, 0, 1, 1, true));
        hint = new TextBlock { FontSize = 12, Opacity = 0.65, TextWrapping = TextWrapping.Wrap, Text = Loc.T("Окно, которое было активным, встанет в выбранную ячейку.") };
        var root = new StackPanel { Spacing = 6 };
        root.Children.Add(wrap); root.Children.Add(hint);
        return root;
    }

    Button Cell(string tip, double x, double y, double w, double h, bool max)
    {
        const double W = 42, H = 28;
        var fill = new Border
        {
            Width = Math.Max(4, w * W - 2), Height = Math.Max(4, h * H - 2), CornerRadius = new CornerRadius(2),
            Background = new SolidColorBrush(Color.FromRgb(217, 119, 87)),
        };
        Canvas.SetLeft(fill, x * W + 1); Canvas.SetTop(fill, y * H + 1);
        var cv = new Canvas { Width = W, Height = H };
        cv.Children.Add(fill);
        var frame = new Border { Child = cv, BorderBrush = new SolidColorBrush(Color.FromArgb(120, 128, 128, 128)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3) };
        var b = new Button { Content = frame, Padding = new Thickness(3), Margin = new Thickness(0, 0, 6, 6) };
        ToolTip.SetTip(b, tip);
        b.Click += (_, _) =>
        {
            bool ok = OperatingSystem.IsWindows() ? WindowSnap.Apply(target, x, y, w, h, max) : LinuxSnap.Apply(target, x, y, w, h, max);
            if (hint != null) hint.Text = ok ? Loc.T("Готово: ") + tip : Loc.T("Не вышло: сделай нужное окно активным и наведи на остров (окна программ от администратора не двигаются).");
        };
        return b;
    }
}
