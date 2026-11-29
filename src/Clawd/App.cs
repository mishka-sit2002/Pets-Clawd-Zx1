using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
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
    static DecorWindow? decor;
    static FlyoutHandle? handle;
    static StartPanelWindow? startPanel;

    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Dark;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        Reporter.Init();                   // unhandled errors go to the crash log
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d)
        {
            d.ShutdownMode = ShutdownMode.OnMainWindowClose;
            Settings.Load();               // settings.json: what the user has switched on and off
            Wizard.Load();                 // first launch / first launch after an update?
            d.MainWindow = new PetWindow();
            corner = new CornerWindow();   // stays hidden until December
            stats = new StatsWindow();     // feelings panel at the left end of the taskbar
            stage = new StageWindow();     // mascot outings on the taskbar
            decor = new DecorWindow();     // poles, garland and ice on the taskbar (New Year season)
            NY.Start();                    // owner address (папа/мама), asked once
            zex = new ZexWindow();         // Zex Bug junior: rare New Year guest
            game = new GameWindow();       // Game-mode viewer: stays hidden until the mode is switched on
            startPanel = new StartPanelWindow();   // Clawd's panel next to the Start menu
            handle = new FlyoutHandle();   // quick-settings tab at the right edge (can be switched off)
            Updater.Start();               // cleans up after an update, checks files and new versions in the background
            Reporter.Start();              // offers to send crash reports (only if the user allowed it)
            Wizard.Start();                // quick setup (licence, who you are, features) when needed
        }
        base.OnFrameworkInitializationCompleted();
    }
}
