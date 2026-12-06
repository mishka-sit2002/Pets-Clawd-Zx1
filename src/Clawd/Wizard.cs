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
        try { Directory.CreateDirectory(Dir); Io.WriteAtomic(FilePath, JsonSerializer.Serialize(S, new JsonSerializerOptions { WriteIndented = true })); } catch (Exception ex0) { Diag.Warn(ex0); }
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
        catch (Exception ex0) { Diag.Warn(ex0); }
        return Loc.T("MIT License. Полный текст: файл LICENSE в репозитории Clawd.");
    }

    /// <summary>What is new in this version, shown to people who have just updated.</summary>
    public static string WhatsNew(string version) => version.StartsWith("0.3") ?
        Loc.T("• Остров сверху экрана: музыка, раскладка окон и таймеры лимитов.\n") +
        Loc.T("• Режим съёмки: можно рисовать путь крабу или запустить новогодний трейлер.\n") +
        Loc.T("• Резиновая уточка, новые сценки в квартире и полный перевод на английский язык.\n") +
        Loc.T("• Исправления стабильности, обновлений и отчётов об ошибках.") :
        version.StartsWith("0.2") ?
        Loc.T("• Новогодний сезон: гирлянда на столбиках, лёд, снег, шапка и шарф.\n") +
        Loc.T("• Клавд скользит по льду, лепит снеговиков и крепости; без варежек у него мёрзнут руки.\n") +
        Loc.T("• Зекс Баг-младший: паучок Zx1 заходит в гости.\n") +
        Loc.T("• Своя квартира: подъезд, лестница, второй этаж с ёлкой, спит и ест дома (DGX Spark вместо дата-центра).\n") +
        Loc.T("• Боковая панель и окно настроек: всё можно отключить, в том числе «мама / папа».\n") +
        Loc.T("• Новая ручка настроек вместо стрелки «‹»: «остров» сверху или линия у края, нажми или потяни её.\n") +
        Loc.T("• Размер интерфейса (4 варианта) и светлая / тёмная тема: Настройки → Внешний вид.\n") +
        Loc.T("• Обновления, восстановление файлов и отчёты об ошибках.") :
        Loc.T("Исправления и улучшения.");
}

class WizardWindow : Window
{
    sealed record Page(string Title, Control Body, Func<bool>? CanNext = null, bool IsLicense = false);

    readonly List<Page> pages = new();
    readonly ContentControl host = new();
    readonly TextBlock step = new() { Opacity = 0.6, FontSize = 12 };
    readonly Button back = new() { Content = Loc.T("Назад") }, next = new() { Content = Loc.T("Далее") }, decline = new() { Content = Loc.T("Не принимаю") };
    int idx;
    bool finished, quitting;

    /// <summary>No licence, no Clawd: a normal shutdown (saves stats, removes the tray icon) instead of Environment.Exit.</summary>
    void Quit()
    {
        if (quitting) return;
        quitting = true;
        if (Application.Current?.ApplicationLifetime is Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime d) d.Shutdown(); else Environment.Exit(0);
    }

    public WizardWindow(bool first)
    {
        Title = Loc.T("Clawd: быстрая настройка");
        Width = 580 * Ui.Scale; Height = 600 * Ui.Scale; CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;

        var checks = new List<(CheckBox cb, Opt o)>();

        // 1. welcome / what is new
        var welcome = new StackPanel { Spacing = 8 };
        if (first)
            welcome.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = Loc.T("Привет! Я Клавд, питомец, который живёт на твоей панели задач. Давай за минуту настроим, как мне себя вести.") });
        else
        {
            welcome.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = Loc.T("Clawd обновился до версии ") + Updater.CurrentVersion + Loc.T(". Что нового:") });
            welcome.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Opacity = 0.85, Text = Wizard.WhatsNew(Updater.CurrentVersion) });
            welcome.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Text = Loc.T("Дальше можно выбрать, какие новинки тебе нужны.") });
        }
        pages.Add(new Page(first ? Loc.T("Добро пожаловать") : Loc.T("Что нового"), welcome));

        // 2. licence
        if (Wizard.S.LicenseAccepted == null)
        {
            var lic = new CheckBox { Content = Loc.T("Я принимаю условия лицензии MIT") };
            lic.IsCheckedChanged += (_, _) => Refresh();
            var body = new StackPanel { Spacing = 8 };
            body.Children.Add(new TextBlock { Text = Loc.T("Clawd с открытым исходным кодом, лицензия MIT."), Opacity = 0.8 });
            body.Children.Add(new ScrollViewer { Height = 300, Content = new TextBox { Text = Wizard.LicenseText(), IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, FontSize = 12 } });
            body.Children.Add(lic);
            pages.Add(new Page(Loc.T("Лицензия"), body, () => lic.IsChecked == true, true));
        }

        // 3. who is the user
        if (!NY.OwnerSet)
        {
            var who = new StackPanel { Spacing = 6 };
            who.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Opacity = 0.8, Text = Loc.T("Клавд может называть тебя папой или мамой. Это можно выключить на следующем шаге, если не хочется.") });
            foreach (var (text, v) in new[] { (Loc.T("Мальчик (буду звать папой)"), "m"), (Loc.T("Девочка (буду звать мамой)"), "f"), (Loc.T("Не хочу говорить"), "-") })
            {
                var rb = new RadioButton { Content = text, GroupName = "who" };
                rb.IsCheckedChanged += (_, _) => { if (rb.IsChecked == true) NY.SetOwner(v); };
                who.Children.Add(rb);
            }
            pages.Add(new Page(Loc.T("Кто ты?"), who));
        }

        // 4. features: all the switches
        var feat = new StackPanel { Spacing = 4 };
        feat.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Opacity = 0.8, Text = Loc.T("Всё это можно поменять позже в настройках.") });
        foreach (var o in Settings.Options)
        {
            var cb = new CheckBox { Content = o.Title, IsChecked = o.Get() };
            cb.IsCheckedChanged += (_, _) => { if (cb.IsChecked != o.Get()) o.Set(cb.IsChecked == true); };
            checks.Add((cb, o));
            feat.Children.Add(cb);
            feat.Children.Add(new TextBlock { Text = o.Hint, Opacity = 0.55, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(28, -2, 0, 4) });
        }
        var all = new Button { Content = Loc.T("Всё включить") };
        all.Click += (_, _) => { foreach (var (cb, o) in checks) { cb.IsChecked = true; o.Set(true); } };
        var min = new Button { Content = Loc.T("Только бегает") };
        min.Click += (_, _) => { Settings.Minimal(); foreach (var (cb, o) in checks) cb.IsChecked = o.Get(); };
        feat.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 8, 0, 0), Children = { all, min } });
        pages.Add(new Page(Loc.T("Что включить"), new ScrollViewer { Height = 380, Content = feat }));

        // 5. how to open the settings (the handle)
        var hs = new StackPanel { Spacing = 8 };
        hs.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Opacity = 0.8, Text = Loc.T("Как тебе удобнее открывать быстрые настройки? Ручку можно нажать или потянуть (остров вниз, линию влево). Настройки есть и в меню по ПКМ на Клавде, и в значке у часов.") });
        var lenBox = new ComboBox
        {
            ItemsSource = new[] { Loc.T("Короткая линия"), Loc.T("Средняя линия"), Loc.T("Длинная линия (легче подтянуть)") },
            SelectedIndex = Settings.D.HandleLength == "short" ? 0 : Settings.D.HandleLength == "long" ? 2 : 1,
            Margin = new Thickness(30, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left,
        };
        lenBox.SelectionChanged += (_, _) => { Settings.D.HandleLength = lenBox.SelectedIndex == 0 ? "short" : lenBox.SelectedIndex == 2 ? "long" : "medium"; Settings.Save(); };
        void SyncLen() => lenBox.IsVisible = Settings.D.Panel && Settings.D.HandleStyle == "line";
        var orange = new SolidColorBrush(Color.FromRgb(217, 119, 87));
        var opts = new (Control prev, string text, string key)[]
        {
            (new Border { Width = 56, Height = 18, CornerRadius = new CornerRadius(9), Background = new SolidColorBrush(Color.FromRgb(8, 8, 10)), BorderBrush = new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)), BorderThickness = new Thickness(1),
                          Child = new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(4), Background = orange } },
             Loc.T("Остров: капсула сверху по центру экрана"), "island"),
            (new Grid { Width = 56, Height = 30, Children = { new Border { Width = 4, Height = 30, CornerRadius = new CornerRadius(2), Background = orange, HorizontalAlignment = HorizontalAlignment.Right } } },
             Loc.T("Линия: тонкая полоска у правого края"), "line"),
            (new TextBlock { Width = 56, Text = "—", TextAlignment = TextAlignment.Center, Opacity = 0.6 },
             Loc.T("Без ручки: только ПКМ по Клавду и значок у часов"), "off"),
        };
        foreach (var (prev, text, key) in opts)
        {
            var rb = new RadioButton
            {
                GroupName = "handle",
                IsChecked = key == "off" ? !Settings.D.Panel : Settings.D.Panel && Settings.D.HandleStyle == key,
                Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { prev, new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center } } },
            };
            rb.IsCheckedChanged += (_, _) =>
            {
                if (rb.IsChecked != true) return;
                if (key == "off") Settings.D.Panel = false; else { Settings.D.Panel = true; Settings.D.HandleStyle = key; }
                Settings.Save(); SyncLen();
            };
            hs.Children.Add(rb);
        }
        hs.Children.Add(lenBox); SyncLen();
        pages.Add(new Page(Loc.T("Ручка настроек"), hs));

        // 6. updates and reports
        var upd = new StackPanel { Spacing = 8 };
        var auto = new CheckBox { Content = Loc.T("Обновлять автоматически"), IsChecked = Settings.D.AutoUpdate };
        auto.IsCheckedChanged += (_, _) => { Settings.D.AutoUpdate = auto.IsChecked == true; Settings.Save(); };
        var mode = new ComboBox { ItemsSource = new[] { Loc.T("Частичное: только изменившиеся файлы"), Loc.T("Полное: все файлы") }, SelectedIndex = Settings.D.UpdateMode == "full" ? 1 : 0, HorizontalAlignment = HorizontalAlignment.Stretch };
        mode.SelectionChanged += (_, _) => { Settings.D.UpdateMode = mode.SelectedIndex == 1 ? "full" : "partial"; Settings.Save(); };
        var rep = new ComboBox
        {
            ItemsSource = new[] { Loc.T("Не отправлять отчёты об ошибках"), Loc.T("Спрашивать, прежде чем открыть отчёт на GitHub"), Loc.T("Отправлять автоматически (нужен ReportEndpoint)") },
            SelectedIndex = Settings.D.ReportMode == "auto" ? 2 : Settings.D.ReportMode == "ask" ? 1 : 0, HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        rep.SelectionChanged += (_, _) => { Settings.D.ReportMode = rep.SelectedIndex == 2 ? "auto" : rep.SelectedIndex == 1 ? "ask" : "off"; Settings.Save(); };
        upd.Children.Add(auto); upd.Children.Add(mode);
        upd.Children.Add(new TextBlock { Text = Loc.T("Отчёты об ошибках"), FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 10, 0, 0) });
        upd.Children.Add(rep);
        upd.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, Opacity = 0.6, FontSize = 12, Text = Loc.T("В отчёте только версия, система и текст ошибки: ни имени, ни путей, ни переписки.") });
        pages.Add(new Page(Loc.T("Обновления и ошибки"), upd));

        // 7. done
        pages.Add(new Page(Loc.T("Готово!"), new TextBlock { TextWrapping = TextWrapping.Wrap, Text = Loc.T("Всё сохранено. Поменять можно в любой момент: ПКМ по Клавду → «Настройки…», значок у часов или ручка настроек (остров сверху / линия у края).") }));

        back.Click += (_, _) => { idx--; Render(); };
        next.Click += (_, _) => { if (idx == pages.Count - 1) Finish(); else { idx++; Render(); } };
        decline.Click += (_, _) => Quit();   // no licence, no Clawd
        Closing += (_, _) => { if (!finished && Wizard.S.LicenseAccepted == null && pages.Any(p => p.IsLicense)) Quit(); };   // the cross must not skip the licence

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(decline); buttons.Children.Add(back); buttons.Children.Add(next);
        var root = new DockPanel { Margin = new Thickness(20) };
        DockPanel.SetDock(buttons, Dock.Bottom); DockPanel.SetDock(step, Dock.Top);
        root.Children.Add(buttons); root.Children.Add(step); root.Children.Add(host);
        Content = Ui.Scaled(root, out _);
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
        step.Text = Loc.F("Шаг {0} из {1}", idx + 1, pages.Count);
        host.Content = new StackPanel
        {
            Spacing = 10, Margin = new Thickness(0, 8, 0, 8),
            Children = { new TextBlock { Text = p.Title, FontSize = 22, FontWeight = FontWeight.SemiBold }, p.Body },
        };
        back.IsEnabled = idx > 0;
        decline.IsVisible = p.IsLicense;
        next.Content = idx == pages.Count - 1 ? Loc.T("Готово") : Loc.T("Далее");
        Refresh();
    }

    void Finish()
    {
        if (pages.Any(p => p.IsLicense)) Wizard.S.LicenseAccepted = DateTime.UtcNow.ToString("u");
        Wizard.S.LastSeenVersion = Updater.CurrentVersion;
        Wizard.S.Completed = true;
        finished = true;
        Wizard.Save();
        Settings.Save();
        Close();
    }
}
