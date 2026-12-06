using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;

namespace Clawd;

/// <summary>Building blocks of the "Google settings" look (Pixel / Material): a big title, plain rows (title + value), section captions, pill sliders, choice dialogs. Colours follow the theme.</summary>
static class GUi
{
    static IBrush B(byte r, byte g, byte b, byte a = 255) => new SolidColorBrush(Color.FromArgb(a, r, g, b));
    public static IBrush Bg => Ui.Light ? B(250, 250, 252) : B(18, 18, 18);
    public static IBrush Fg => Ui.Light ? B(28, 28, 30) : B(232, 232, 234);
    public static IBrush Sub => Ui.Light ? B(95, 99, 104) : B(160, 160, 166);
    public static IBrush Line => Ui.Light ? B(0, 0, 0, 26) : B(255, 255, 255, 28);
    public static IBrush Hover => Ui.Light ? B(0, 0, 0, 13) : B(255, 255, 255, 14);
    public static IBrush DialogBg => Ui.Light ? B(255, 255, 255) : B(38, 38, 42);
    public static readonly IBrush Accent = B(217, 119, 87);

    public static Control Title(string text) => new TextBlock { Text = text, FontSize = 34, FontWeight = FontWeight.Normal, Foreground = Fg, Margin = new Thickness(24, 20, 24, 20), TextWrapping = TextWrapping.Wrap };
    public static Control Section(string text) => new TextBlock { Text = text, FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = Accent, Margin = new Thickness(24, 22, 24, 4) };
    public static Control Divider() => new Border { Height = 1, Background = Line, Margin = new Thickness(0, 10) };

    /// <summary>A plain row: the title, under it a grey value or hint, optionally something on the right. Clickable when click is given.</summary>
    public static Border Row(string title, string? sub = null, Action? click = null, Control? trailing = null)
    {
        var texts = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(new TextBlock { Text = title, FontSize = 16, Foreground = Fg, TextWrapping = TextWrapping.Wrap });
        texts.Children.Add(new TextBlock { Text = sub ?? "", FontSize = 14, Foreground = Sub, TextWrapping = TextWrapping.Wrap, IsVisible = !string.IsNullOrEmpty(sub) });
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        grid.Children.Add(texts);
        if (trailing != null)
        {
            trailing.Margin = new Thickness(16, 0, 0, 0);
            trailing.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(trailing, 1);
            grid.Children.Add(trailing);
        }
        var row = new Border { Padding = new Thickness(24, 13), Background = Brushes.Transparent, Child = grid };
        if (click != null)
        {
            row.Cursor = new Cursor(StandardCursorType.Hand);
            row.PointerEntered += (_, _) => row.Background = Hover;
            row.PointerExited += (_, _) => row.Background = Brushes.Transparent;
            row.PointerReleased += (_, e) => { if (e.InitialPressMouseButton == MouseButton.Left) click(); };
        }
        return row;
    }

    public static void SetSub(Border row, string text)
    {
        if (row.Child is Grid g && g.Children[0] is StackPanel sp && sp.Children[1] is TextBlock t) { t.Text = text; t.IsVisible = text != ""; }
    }

    public static Border SwitchRow(string title, string? sub, Func<bool> get, Action<bool> set)
    {
        var sw = new ToggleSwitch { IsChecked = get(), OnContent = "", OffContent = "", IsHitTestVisible = false };
        foreach (var k in new[] { "ToggleSwitchFillOn", "ToggleSwitchFillOnPointerOver", "ToggleSwitchFillOnPressed" }) sw.Resources[k] = Accent;
        return Row(title, sub, () => { bool on = sw.IsChecked != true; sw.IsChecked = on; set(on); }, sw);
    }

    /// <summary>A row that shows the chosen option; a click opens a dialog with all options.</summary>
    public static Border ChoiceRow(Window owner, string title, string[] options, Func<int> get, Action<int> set)
    {
        Border row = null!;
        row = Row(title, options[Math.Clamp(get(), 0, options.Length - 1)], () => ChoiceDialog.Show(owner, title, options, get(), i => { set(i); SetSub(row, options[i]); }));
        return row;
    }

    /// <summary>A title with the chosen step under it and a pill slider with snapping steps (like the size sliders in Android settings). commit runs when the slider is let go.</summary>
    public static Control SliderRow(string title, string[] labels, Func<int> get, Action<int> commit)
    {
        var head = Row(title, labels[Math.Clamp(get(), 0, labels.Length - 1)]);
        var slider = new Slider { Minimum = 0, Maximum = labels.Length - 1, Value = get(), TickFrequency = 1, IsSnapToTickEnabled = true, Margin = new Thickness(24, 0, 24, 8) };
        foreach (var k in new[] { "SliderTrackValueFill", "SliderTrackValueFillPointerOver", "SliderTrackValueFillPressed" }) slider.Resources[k] = Accent;
        slider.PropertyChanged += (_, e) => { if (e.Property == RangeBase.ValueProperty) SetSub(head, labels[Math.Clamp((int)Math.Round(slider.Value), 0, labels.Length - 1)]); };
        void Done() { int i = (int)Math.Round(slider.Value); if (i != get()) commit(i); }
        slider.AddHandler(InputElement.PointerReleasedEvent, (_, _) => Done(), RoutingStrategies.Tunnel | RoutingStrategies.Bubble, true);
        slider.AddHandler(InputElement.KeyUpEvent, (_, _) => Done(), RoutingStrategies.Tunnel | RoutingStrategies.Bubble, true);
        var p = new StackPanel();
        p.Children.Add(head); p.Children.Add(slider);
        return p;
    }
}

/// <summary>A round-cornered dialog with radio options, like Material dialogs. Choosing an option applies it and closes.</summary>
sealed class ChoiceDialog : Window
{
    bool closed;

    public static void Show(Window owner, string title, string[] options, int selected, Action<int> chosen)
    {
        var d = new ChoiceDialog(title, options, selected, chosen);
        _ = d.ShowDialog(owner);
    }

    ChoiceDialog(string title, string[] options, int selected, Action<int> chosen)
    {
        SystemDecorations = SystemDecorations.None;
        Background = Brushes.Transparent;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        Width = 340 * Ui.Scale; SizeToContent = SizeToContent.Height; CanResize = false; ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var list = new StackPanel { Spacing = 2 };
        list.Children.Add(new TextBlock { Text = title, FontSize = 22, Foreground = GUi.Fg, Margin = new Thickness(8, 0, 8, 12), TextWrapping = TextWrapping.Wrap });
        for (int i = 0; i < options.Length; i++)
        {
            int idx = i;
            var rb = new RadioButton { Content = options[i], IsChecked = i == selected, GroupName = "choice", FontSize = 16, Foreground = GUi.Fg, Padding = new Thickness(8, 8), HorizontalAlignment = HorizontalAlignment.Stretch };
            rb.IsCheckedChanged += (_, _) => { if (rb.IsChecked == true && idx != selected) { chosen(idx); Finish(); } };
            list.Children.Add(rb);
        }
        var card = new Border
        {
            Margin = new Thickness(8), Padding = new Thickness(20), CornerRadius = new CornerRadius(28),
            Background = GUi.DialogBg, BorderBrush = GUi.Line, BorderThickness = new Thickness(1), Child = list,
        };
        Content = Ui.Scaled(card, out _);
        Deactivated += (_, _) => Finish();
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Finish(); };
    }

    void Finish() { if (closed) return; closed = true; Close(); }
}
