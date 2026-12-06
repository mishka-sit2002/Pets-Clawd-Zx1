using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Clawd;

/// <summary>A running timer (kept in settings.json so it survives a restart).</summary>
public sealed class TimerEntry
{
    public string Name { get; set; } = "";
    public long EndUtcTicks { get; set; }
}

/// <summary>Limit timers: "ChatGPT ran out of messages, 5 hours" -> the island tells when it is time to write again.</summary>
sealed class TimerModule : IslandModule
{
    public override string Id => "timer";
    public override string Title => Loc.T("Таймеры лимитов");
    public override string Glyph => "⏳";
    public override string? Icon => IslandStyle.IconTimer;

    TextBox? name;
    StackPanel? list;
    readonly List<(TimerEntry t, TextBlock lab)> labels = new();

    static DateTime End(TimerEntry t) => new(Math.Clamp(t.EndUtcTicks, DateTime.MinValue.Ticks, DateTime.MaxValue.Ticks), DateTimeKind.Utc);   // a broken settings.json must not throw every second
    static string Fmt(TimeSpan t)
    {
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}";
    }

    public override string? Peek
    {
        get
        {
            var t = Settings.D.IslandTimers.OrderBy(End).FirstOrDefault();
            return t == null ? null : t.Name + "  " + Fmt(End(t) - DateTime.UtcNow);
        }
    }

    public override Control BuildPanel()
    {
        name = new TextBox { Watermark = Loc.T("Название (например, ChatGPT)"), MaxLength = 20 };
        list = new StackPanel { Spacing = 4 };
        var presets = new WrapPanel();
        foreach (var (text, min) in new[] { (Loc.T("30 мин"), 30), (Loc.T("1 ч"), 60), (Loc.T("3 ч"), 180), (Loc.T("5 ч"), 300) })
        {
            var b = new Button { Content = text, Margin = new Thickness(0, 0, 6, 6) };
            b.Click += (_, _) => Add((name?.Text ?? "").Trim(), min);
            presets.Children.Add(b);
        }
        var root = new StackPanel { Spacing = 6 };
        root.Children.Add(name); root.Children.Add(presets); root.Children.Add(list);
        Rebuild();
        return root;
    }

    void Add(string n, int minutes)
    {
        Settings.D.IslandTimers.Add(new TimerEntry { Name = n == "" ? Loc.T("Таймер") : n, EndUtcTicks = DateTime.UtcNow.AddMinutes(minutes).Ticks });
        Settings.Save();
        Rebuild();
    }

    void Rebuild()
    {
        if (list == null) return;
        list.Children.Clear(); labels.Clear();
        foreach (var t in Settings.D.IslandTimers.ToList())
        {
            var lab = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
            var x = new Button { Content = "✕", Padding = new Thickness(7, 2) };
            x.Click += (_, _) => { Settings.D.IslandTimers.Remove(t); Settings.Save(); Rebuild(); };
            var row = new DockPanel();
            DockPanel.SetDock(x, Dock.Right);
            row.Children.Add(x); row.Children.Add(lab);
            labels.Add((t, lab)); list.Children.Add(row);
        }
        if (labels.Count == 0) list.Children.Add(new TextBlock { Text = Loc.T("Таймеров нет. Выбери время, и остров напомнит."), Opacity = 0.6, FontSize = 12, TextWrapping = TextWrapping.Wrap });
        SyncLabels();
    }

    void SyncLabels() { var now = DateTime.UtcNow; foreach (var (t, lab) in labels) lab.Text = t.Name + "   " + Fmt(End(t) - now); }

    public override void Tick()
    {
        var now = DateTime.UtcNow;
        bool changed = false;
        foreach (var t in Settings.D.IslandTimers.ToList())
            if (End(t) <= now) { Settings.D.IslandTimers.Remove(t); changed = true; Say(Loc.F("«{0}»: время вышло", t.Name)); }
        if (changed) { Settings.Save(); Rebuild(); }
        else SyncLabels();
    }
}
