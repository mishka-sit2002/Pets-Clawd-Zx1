using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace Clawd;

/// <summary>Settings in the Google (Pixel) style: a big title, plain rows with the current value, sub-pages with a back arrow, a ⋮ menu for the rest.</summary>
class SettingsWindow : Window
{
    readonly List<(Func<string> title, Func<Control> build)> stack = new();
    readonly ScrollViewer body = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    readonly Button back = Flat("←"), more = Flat("⋮");
    Border? statusRow;
    bool langChanged;

    static Button Flat(string glyph) => new()
    {
        Content = glyph, FontSize = 22, Width = 48, Height = 48, Padding = new Thickness(0), Background = Brushes.Transparent, BorderThickness = new Thickness(0),
        HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
    };

    public SettingsWindow()
    {
        Title = "Clawd";
        Width = 440 * Ui.Scale; Height = 700 * Ui.Scale; CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        back.HorizontalAlignment = HorizontalAlignment.Left; back.Margin = new Thickness(8, 0, 0, 0);
        more.HorizontalAlignment = HorizontalAlignment.Right; more.Margin = new Thickness(0, 0, 8, 0);
        back.Click += (_, _) => Back();
        more.Click += (_, _) => MoreMenu();
        var bar = new Grid { Height = 56 };
        bar.Children.Add(back); bar.Children.Add(more);
        var shell = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        Grid.SetRow(body, 1);
        shell.Children.Add(bar); shell.Children.Add(body);
        Content = Ui.Scaled(shell, out _);

        stack.Add((() => Loc.T("Настройки"), Root));
        Render();

        void OnStatus() => Dispatcher.UIThread.Post(() => { if (statusRow != null) GUi.SetSub(statusRow, Updater.Status); });
        Updater.StatusChanged += OnStatus;
        void OnTheme(object? s, EventArgs e) => Render();
        if (Application.Current is { } app) app.ActualThemeVariantChanged += OnTheme;
        Closed += (_, _) => { Updater.StatusChanged -= OnStatus; if (Application.Current is { } a) a.ActualThemeVariantChanged -= OnTheme; };
    }

    void Go(Func<string> title, Func<Control> build) { stack.Add((title, build)); Render(); }
    void Back() { if (stack.Count > 1) { stack.RemoveAt(stack.Count - 1); Render(); } }

    void Render()
    {
        Background = GUi.Bg;
        back.Foreground = GUi.Fg; more.Foreground = GUi.Fg;
        back.IsVisible = stack.Count > 1;
        statusRow = null;
        var (title, build) = stack[^1];
        var page = new StackPanel();
        page.Children.Add(GUi.Title(title()));
        if (langChanged) page.Children.Add(GUi.Row(Loc.T("Язык применится везде после перезапуска"), Loc.T("Нажми, чтобы перезапустить Clawd"), () => Updater.Restart()));
        page.Children.Add(build());
        page.Children.Add(new Border { Height = 32 });
        body.Content = page;
        body.Offset = new Vector(0, 0);
    }

    void MoreMenu()
    {
        var menu = new ContextMenu();
        menu.Items.Add(Item(Loc.T("Мастер настройки…"), () => Wizard.ShowAgain()));
        menu.Items.Add(Item(Loc.T("Сообщить о проблеме…"), () => Reporter.Manual()));
        menu.Items.Add(Item(Loc.T("Открыть папку модов"), () => Mods.OpenFolder()));
        menu.Open(more);
    }

    static MenuItem Item(string text, Action a) { var i = new MenuItem { Header = text }; i.Click += (_, _) => a(); return i; }

    // ---------------- pages ----------------
    static string ThemeName() => Settings.D.UiTheme == "light" ? Loc.T("Светлая") : Settings.D.UiTheme == "system" ? Loc.T("Как в системе") : Loc.T("Тёмная");
    static string SizeName() => Settings.D.UiScale switch { "tiny" => Loc.T("Компактный"), "small" => Loc.T("Меньше среднего"), "large" => Loc.T("Больше среднего"), _ => Loc.T("Средний") };
    static string HandleName() => !Settings.D.Panel ? Loc.T("Выключена") : Settings.D.HandleStyle == "line" ? Loc.T("Линия") : Loc.T("Остров");

    Control Root()
    {
        var p = new StackPanel();
        p.Children.Add(GUi.Row(Loc.T("Внешний вид"), ThemeName() + " · " + SizeName(), () => Go(() => Loc.T("Внешний вид"), Appearance)));
        p.Children.Add(GUi.Row(Loc.T("Ручка и остров"), HandleName(), () => Go(() => Loc.T("Ручка и остров"), IslandPage)));
        p.Children.Add(GUi.Row(Loc.T("Питомец"), Loc.T("Мама / папа, звуки и всё остальное"), () => Go(() => Loc.T("Питомец"), PetPage)));
        p.Children.Add(GUi.Row(Loc.T("Обновления"), Loc.F("Версия {0}", Updater.CurrentVersion), () => Go(() => Loc.T("Обновления"), UpdatesPage)));
        p.Children.Add(GUi.Divider());

        var langs = new[] { Loc.T("Как в системе"), "Русский", "English" };
        p.Children.Add(GUi.ChoiceRow(this, Loc.T("Язык"), langs,
            () => Settings.D.Language == "ru" ? 1 : Settings.D.Language == "en" ? 2 : 0,
            i => { Settings.D.Language = i == 1 ? "ru" : i == 2 ? "en" : "auto"; Settings.Save(); langChanged = true; Dispatcher.UIThread.Post(Render); }));

        var reports = new[] { Loc.T("Не отправлять"), Loc.T("Спрашивать, прежде чем открыть отчёт на GitHub"), Loc.T("Отправлять автоматически (нужен ReportEndpoint)") };
        p.Children.Add(GUi.ChoiceRow(this, Loc.T("Отчёты об ошибках"), reports,
            () => Settings.D.ReportMode == "auto" ? 2 : Settings.D.ReportMode == "ask" ? 1 : 0,
            i => { Settings.D.ReportMode = i == 2 ? "auto" : i == 1 ? "ask" : "off"; Settings.Save(); }));
        return p;
    }

    Control Appearance()
    {
        var p = new StackPanel();
        p.Children.Add(GUi.ChoiceRow(this, Loc.T("Тема"), new[] { Loc.T("Тёмная"), Loc.T("Светлая"), Loc.T("Как в системе") },
            () => Settings.D.UiTheme == "light" ? 1 : Settings.D.UiTheme == "system" ? 2 : 0,
            i => { Settings.D.UiTheme = i == 1 ? "light" : i == 2 ? "system" : "dark"; Settings.Save(); Ui.ApplyTheme(); }));
        p.Children.Add(GUi.SliderRow(Loc.T("Размер интерфейса"),
            new[] { Loc.T("Компактный (для маленьких мониторов)"), Loc.T("Меньше среднего"), Loc.T("Средний"), Loc.T("Больше среднего") },
            () => Settings.D.UiScale == "tiny" ? 0 : Settings.D.UiScale == "small" ? 1 : Settings.D.UiScale == "large" ? 3 : 2,
            i => { Settings.D.UiScale = new[] { "tiny", "small", "medium", "large" }[i]; Settings.Save(); Dispatcher.UIThread.Post(() => { Close(); Ui.OpenClassic(); }); }));   // this window reopens at the new size
        return p;
    }

    Control IslandPage()
    {
        var p = new StackPanel();
        p.Children.Add(GUi.SwitchRow(Loc.T("Показывать ручку настроек"), Loc.T("Остров сверху или линия у края экрана"), () => Settings.D.Panel, v => { Settings.D.Panel = v; Settings.Save(); }));
        p.Children.Add(GUi.ChoiceRow(this, Loc.T("Вид ручки"), new[] { Loc.T("Остров (сверху по центру)"), Loc.T("Линия (у правого края)") },
            () => Settings.D.HandleStyle == "line" ? 1 : 0, i => { Settings.D.HandleStyle = i == 1 ? "line" : "island"; Settings.Save(); }));
        p.Children.Add(GUi.ChoiceRow(this, Loc.T("Длина линии"), new[] { Loc.T("Короткая"), Loc.T("Средняя"), Loc.T("Длинная") },
            () => Settings.D.HandleLength == "short" ? 0 : Settings.D.HandleLength == "long" ? 2 : 1,
            i => { Settings.D.HandleLength = i == 0 ? "short" : i == 2 ? "long" : "medium"; Settings.Save(); }));
        p.Children.Add(GUi.Section(Loc.T("Модули острова")));
        foreach (var m in IslandModules.All.Where(m => m.Available))
        {
            var mod = m;
            p.Children.Add(GUi.SwitchRow(mod.Glyph + "  " + mod.Title, null, () => IslandModules.IsOn(mod.Id), v => IslandModules.SetOn(mod.Id, v)));
        }
        return p;
    }

    Control PetPage()
    {
        var p = new StackPanel();
        foreach (var o in Settings.Options) p.Children.Add(GUi.SwitchRow(o.Title, o.Hint, o.Get, o.Set));
        p.Children.Add(GUi.Divider());
        p.Children.Add(GUi.Row(Loc.T("Только бегает"), Loc.T("Выключить всё необязательное"), () => { Settings.Minimal(); Render(); }));
        return p;
    }

    Control UpdatesPage()
    {
        var p = new StackPanel();
        p.Children.Add(GUi.SwitchRow(Loc.T("Обновлять автоматически"), null, () => Settings.D.AutoUpdate, v => { Settings.D.AutoUpdate = v; Settings.Save(); }));
        p.Children.Add(GUi.ChoiceRow(this, Loc.T("Способ обновления"), new[] { Loc.T("Частичное: только изменившиеся файлы"), Loc.T("Полное: все файлы (личные данные не трогает)") },
            () => Settings.D.UpdateMode == "full" ? 1 : 0, i => { Settings.D.UpdateMode = i == 1 ? "full" : "partial"; Settings.Save(); }));
        p.Children.Add(GUi.SwitchRow(Loc.T("Бета-версии"), Loc.T("Получать -beta и версии X.Y.5"), () => Settings.D.BetaChannel, v => { Settings.D.BetaChannel = v; Settings.Save(); }));
        p.Children.Add(GUi.Divider());
        statusRow = GUi.Row(Loc.T("Состояние"), Updater.Status);
        p.Children.Add(statusRow);
        p.Children.Add(GUi.Row(Loc.T("Проверить обновления"), null, () => _ = Updater.CheckAndApplyAsync()));
        p.Children.Add(GUi.Row(Loc.T("Проверить файлы"), Loc.T("Скачать заново повреждённые"), () => _ = Updater.RepairAsync()));
        p.Children.Add(GUi.Row(Loc.T("Перезапустить Clawd"), null, () => Updater.Restart()));
        p.Children.Add(GUi.Row(Loc.T("Версия"), Updater.CurrentVersion));
        return p;
    }
}
