using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace Clawd;

public class App : Application
{
    static CornerWindow? corner;
    static StatsWindow? stats;
    static GameWindow? game;
    static StageWindow? stage;
    static ZexWindow? zex;
    static DuckWindow? duck;
    static DecorWindow? decor;
    static FlyoutHandle? handle;
    static IslandWindow? island;
    static IslandSwitcherWindow? islandSwitcher;
    static StartPanelWindow? startPanel;
    static TrayIcon? tray;

    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = Ui.Variant;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        Reporter.Init();                   // unhandled errors go to the crash log
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d)
        {
            Settings.Load();               // settings.json first: Mods.Load() uses the chosen language for logs/example
            Ui.ApplyTheme();               // the saved theme (Initialize() runs before the settings are read)
            Mods.Load();                   // user mods (plain folders, no code): before anything draws
            d.ShutdownMode = ShutdownMode.OnMainWindowClose;
            Wizard.Load();                 // first launch / first launch after an update?
            d.MainWindow = new PetWindow();
            corner = new CornerWindow();   // stays hidden until December
            stats = new StatsWindow();     // feelings panel at the left end of the taskbar
            stage = new StageWindow();     // mascot outings on the taskbar
            decor = new DecorWindow();     // poles, garland and ice on the taskbar (New Year season)
            NY.Start();                    // owner address (папа/мама), asked once
            zex = new ZexWindow();         // Zex Bug junior: rare New Year guest
            duck = new DuckWindow();       // rubber duck (Dec 3 box); created after Zex: both hook World.OutingDone
            game = new GameWindow();       // Game-mode viewer: stays hidden until the mode is switched on
            startPanel = new StartPanelWindow();   // Clawd's panel next to the Start menu
            island = new IslandWindow();   // the Material-style widget capsule
            islandSwitcher = new IslandSwitcherWindow(); // widget switcher docked to the right edge
            handle = new FlyoutHandle();   // quick-settings tab at the right edge (can be switched off)
            StartTray(d);                  // icon in the notification area: settings, panels, quit
            Updater.Start();               // cleans up after an update, checks files and new versions in the background
            Reporter.Start();              // offers to send crash reports (only if the user allowed it)
            Wizard.Start();                // quick setup (licence, who you are, features) when needed
        }
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>The icon next to the clock. Left click opens the settings, right click shows the menu (with "Выход").</summary>
    void StartTray(IClassicDesktopStyleApplicationLifetime d)
    {
        try
        {
            using var ico = typeof(App).Assembly.GetManifestResourceStream("TrayIcon");
            if (ico == null) return;

            static NativeMenuItem Mi(string header, Action a)
            {
                var m = new NativeMenuItem(header);
                m.Click += (_, _) => a();
                return m;
            }

            var menu = new NativeMenu
            {
                Mi(Loc.T("Настройки…"), Ui.OpenClassic),
                Mi(Loc.T("Панель настроек"), () => Ui.ToggleFlyout()),
                Mi(Loc.T("Панель Клавда"), () => Stats.PanelVisible = !Stats.PanelVisible),
                Mi(Loc.T("Папка модов"), Mods.OpenFolder),
                new NativeMenuItem(Loc.T("Режим съёмки"))
                {
                    Menu = new NativeMenu
                    {
                        Items =
                        {
                            Mi(Loc.T("Нарисовать путь"), Director.StartDraw),
                            Mi(Loc.T("Сыграть трейлер"), Director.PlayTrailer),
                            Mi(Loc.T("Остановить съёмку"), Director.Stop),
                            Mi(Loc.T("Папка съёмки"), Director.OpenFolder),
                        }
                    }
                },
                new NativeMenuItemSeparator(),
                Mi(Loc.T("Выход"), () => d.Shutdown()),
            };
            tray = new TrayIcon { Icon = new WindowIcon(ico), ToolTipText = "Clawd", Menu = menu, IsVisible = true };
            tray.Clicked += (_, _) => Ui.OpenClassic();
            TrayIcon.SetIcons(this, new TrayIcons { tray });
            d.Exit += (_, _) => { tray.IsVisible = false; tray.Dispose(); };   // no ghost icon left in the tray
        }
        catch (Exception ex0) { Diag.Warn(ex0); }   // e.g. a Linux desktop without a tray: Clawd works without it
    }
}
