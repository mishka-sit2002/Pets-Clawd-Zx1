using Avalonia;
using System.Reflection;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace Clawd;

public sealed class SetupData
{
    public string LastSeenVersion { get; set; } = "";
    public string? LicenseAccepted { get; set; }
    public bool Completed { get; set; }
}

/// <summary>Quick setup: on the first launch and on the first launch after an update. Licence, who you are, which features you want, updates and reports.</summary>
static class Wizard
{
    public static SetupData S = new();
    public static bool Needed { get; private set; }
    static bool first;

    static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Clawd");
    static string FilePath => Path.Combine(Dir, "setup.json");

    public static void Load()
    {
        try { if (File.Exists(FilePath)) S = JsonSerializer.Deserialize<SetupData>(File.ReadAllText(FilePath)) ?? new(); } catch { S = new(); }
        bool hadData = File.Exists(Path.Combine(Dir, "stats.json")) || File.Exists(Path.Combine(Dir, "name.txt")) || File.Exists(Path.Combine(Dir, "owner.txt"));
        first = !File.Exists(FilePath) && !hadData;                   // really new user
        Needed = first || S.LastSeenVersion != Updater.CurrentVersion || S.LicenseAccepted == null;   // new, updated, or never accepted the licence
    }

    public static void Save()
    {
        try { Directory.CreateDirectory(Dir); File.WriteAllText(FilePath, JsonSerializer.Serialize(S, new JsonSerializerOptions { WriteIndented = true })); } catch { }
    }

    public static void Start()
    {
        if (!Needed) return;
        var tm = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        tm.Tick += (_, _) => { tm.Stop(); new WizardWindow(first).Show(); };
        tm.Start();
    }

    /// <summary>From the settings window: run the setup again.</summary>
    public static void ShowAgain() => new WizardWindow(false).Show();

    public static string LicenseText()
    {
        try
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("LICENSE");
            if (s != null) return new StreamReader(s).ReadToEnd();
        }
        catch { }
        return "MIT License. Полный текст: файл LICENSE в репозитории Clawd.";
    }

    /// <summary>What is new in this version, shown to people who have just updated.</summary>
    public static string WhatsNew(string version) => version.StartsWith("0.2") ?
        "• Новогодний сезон: гирлянда на столбиках, лёд, снег, шапка и шарф.\n" +
        "• Клавд скользит по льду, лепит снеговиков и крепости; без варежек у него мёрзнут руки.\n" +
        "• Зекс Баг-младший: паучок Zx1 заходит в гости.\n" +
        "• Своя квартира: подъезд, лестница, второй этаж с ёлкой, спит и ест дома (DGX Spark вместо дата-центра).\n" +
        "• Боковая панель и окно настроек: всё можно отключить, в том числе «мама / папа».\n" +
        "• Обновления, восстановление файлов и отчёты об ошибках." :
        "Исправления и улучшения.";
}

class WizardWindow : Window
{
    sealed record Page(string Title, Control Body, Func<bool>? CanNext = null, bool IsLicense = false);

    readonly List<Page> pages = new();
    readonly ContentControl host = new();
    readonly TextBlock step = new() { Opacity = 0.6, FontSize = 12 };
    readonly Button back = new() { Content = "Назад" }, next = new() { Content = "Далее" }, decline = new() { Content = "Не принимаю" };
    int idx;

    public WizardWindow(bool first)
    {
        Title = "Clawd: быстрая настройка";
        Width = 580; Height = 600; CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;

        var checks = new List<(CheckBox cb, Opt o)>();

        // 1. welcome / what is new
        var welcome = new StackPanel { Spacing = 8 };
        if (first)
            welcome.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "Привет! Я Клавд, питомец, который живёт на твоей панели задач. Давай за минуту настроим, как мне себя вести." });
        else
        {
            welcome.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "Clawd обновился до версии " + Updater.CurrentVersion + ". Что нового:" });
            welcome.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Opacity = 0.85, Text = Wizard.WhatsNew(Updater.CurrentVersion) });
            welcome.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "Дальше можно выбрать, какие новинки тебе нужны." });
        }
        pages.Add(new Page(first ? "Добро пожаловать" : "Что нового", welcome));

        // 2. licence
        if (Wizard.S.LicenseAccepted == null)
        {
            var lic = new CheckBox { Content = "Я принимаю условия лицензии MIT" };
            lic.IsCheckedChanged += (_, _) => Refresh();
            var body = new StackPanel { Spacing = 8 };
            body.Children.Add(new TextBlock { Text = "Clawd с открытым исходным кодом, лицензия MIT.", Opacity = 0.8 });
            body.Children.Add(new ScrollViewer { Height = 300, Content = new TextBox { Text = Wizard.LicenseText(), IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, FontSize = 12 } });
            body.Children.Add(lic);
            pages.Add(new Page("Лицензия", body, () => lic.IsChecked == true, true));
        }

        // 3. who is the user
        if (!NY.OwnerSet)
        {
            var who = new StackPanel { Spacing = 6 };
            who.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Opacity = 0.8, Text = "Клавд может называть тебя папой или мамой. Это можно выключить на следующем шаге, если не хочется." });
            foreach (var (text, v) in new[] { ("Мальчик (буду звать папой)", "m"), ("Девочка (буду звать мамой)", "f"), ("Не хочу говорить", "-") })
            {
                var rb = new RadioButton { Content = text, GroupName = "who" };
                rb.IsCheckedChanged += (_, _) => { if (rb.IsChecked == true) NY.SetOwner(v); };
                who.Children.Add(rb);
            }
            pages.Add(new Page("Кто ты?", who));
        }

        // 4. features: all the switches
        var feat = new StackPanel { Spacing = 4 };
        feat.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Opacity = 0.8, Text = "Всё это можно поменять позже в настройках." });
        foreach (var o in Settings.Options)
        {
            var cb = new CheckBox { Content = o.Title, IsChecked = o.Get() };
            cb.IsCheckedChanged += (_, _) => { if (cb.IsChecked != o.Get()) o.Set(cb.IsChecked == true); };
            checks.Add((cb, o));
            feat.Children.Add(cb);
            feat.Children.Add(new TextBlock { Text = o.Hint, Opacity = 0.55, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(28, -2, 0, 4) });
        }
        var all = new Button { Content = "Всё включить" };
        all.Click += (_, _) => { foreach (var (cb, o) in checks) { cb.IsChecked = true; o.Set(true); } };
        var min = new Button { Content = "Только бегает" };
        min.Click += (_, _) => { Settings.Minimal(); foreach (var (cb, o) in checks) cb.IsChecked = o.Get(); };
        feat.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 8, 0, 0), Children = { all, min } });
        pages.Add(new Page("Что включить", new ScrollViewer { Height = 380, Content = feat }));

        // 5. updates and reports
        var upd = new StackPanel { Spacing = 8 };
        var auto = new CheckBox { Content = "Обновлять автоматически", IsChecked = Settings.D.AutoUpdate };
        auto.IsCheckedChanged += (_, _) => { Settings.D.AutoUpdate = auto.IsChecked == true; Settings.Save(); };
        var mode = new ComboBox { ItemsSource = new[] { "Частичное: только изменившиеся файлы", "Полное: все файлы" }, SelectedIndex = Settings.D.UpdateMode == "full" ? 1 : 0, HorizontalAlignment = HorizontalAlignment.Stretch };
        mode.SelectionChanged += (_, _) => { Settings.D.UpdateMode = mode.SelectedIndex == 1 ? "full" : "partial"; Settings.Save(); };
        var rep = new ComboBox
        {
            ItemsSource = new[] { "Не отправлять отчёты об ошибках", "Спрашивать, прежде чем открыть отчёт на GitHub", "Отправлять автоматически (нужен ReportEndpoint)" },
            SelectedIndex = Settings.D.ReportMode == "auto" ? 2 : Settings.D.ReportMode == "ask" ? 1 : 0, HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        rep.SelectionChanged += (_, _) => { Settings.D.ReportMode = rep.SelectedIndex == 2 ? "auto" : rep.SelectedIndex == 1 ? "ask" : "off"; Settings.Save(); };
        upd.Children.Add(auto); upd.Children.Add(mode);
        upd.Children.Add(new TextBlock { Text = "Отчёты об ошибках", FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 10, 0, 0) });
        upd.Children.Add(rep);
        upd.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Opacity = 0.6, FontSize = 12, Text = "В отчёте только версия, система и текст ошибки: ни имени, ни путей, ни переписки." });
        pages.Add(new Page("Обновления и ошибки", upd));

        // 6. done
        pages.Add(new Page("Готово!", new TextBlock { TextWrapping = TextWrapping.Wrap, Text = "Всё сохранено. Поменять можно в любой момент: ПКМ по Клавду → «Настройки…» или язычок «‹» у правого края экрана." }));

        back.Click += (_, _) => { idx--; Render(); };
        next.Click += (_, _) => { if (idx == pages.Count - 1) Finish(); else { idx++; Render(); } };
        decline.Click += (_, _) => Environment.Exit(0);   // no licence, no Clawd

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(decline); buttons.Children.Add(back); buttons.Children.Add(next);
        var root = new DockPanel { Margin = new Thickness(20) };
        DockPanel.SetDock(buttons, Dock.Bottom); DockPanel.SetDock(step, Dock.Top);
        root.Children.Add(buttons); root.Children.Add(step); root.Children.Add(host);
        Content = root;
        Render();
    }

    void Refresh()
    {
        var p = pages[idx];
        next.IsEnabled = p.CanNext?.Invoke() ?? true;
    }

    void Render()
    {
        var p = pages[idx];
        step.Text = $"Шаг {idx + 1} из {pages.Count}";
        host.Content = new StackPanel
        {
            Spacing = 10, Margin = new Thickness(0, 8, 0, 8),
            Children = { new TextBlock { Text = p.Title, FontSize = 22, FontWeight = FontWeight.SemiBold }, p.Body },
        };
        back.IsEnabled = idx > 0;
        decline.IsVisible = p.IsLicense;
        next.Content = idx == pages.Count - 1 ? "Готово" : "Далее";
        Refresh();
    }

    void Finish()
    {
        if (pages.Any(p => p.IsLicense)) Wizard.S.LicenseAccepted = DateTime.UtcNow.ToString("u");
        Wizard.S.LastSeenVersion = Updater.CurrentVersion;
        Wizard.S.Completed = true;
        Wizard.Save();
        Settings.Save();
        Close();
    }
}
