using System.Text.Json;

namespace Clawd;

/// <summary>Everything the user can switch on and off. Saved to %LOCALAPPDATA%\Clawd\settings.json.</summary>
public sealed class SettingsData
{
    public bool NewYear { get; set; } = true;          // garland, poles, hat and scarf, snow
    public bool IceAndSnow { get; set; } = true;       // slipping on the ice, building from snow
    public bool Zex { get; set; } = true;              // the Zx1 spider visits
    public bool AddressOwner { get; set; } = true;     // he calls the user мама / папа
    public bool AskForHelp { get; set; } = true;       // asks the user to help with clothes / mittens
    public bool HomeLife { get; set; } = true;         // sleeps and eats at home in the flat (off: old tray behaviour)
    public bool StartPanel { get; set; } = true;       // Clawd's panel next to the Start menu
    public bool Panel { get; set; } = true;            // the settings handle (island or line) is shown
    public bool ModsEnabled { get; set; } = true;   // false: Clawd ignores every mod (also a way out if a mod misbehaves)
    public string HandleStyle { get; set; } = "island";   // island = capsule at the top centre | line = thin line at the right edge
    public string HandleLength { get; set; } = "medium";
    public string IslandModules { get; set; } = "media,snap,timer";   // enabled island modules, in order
    public string ActiveIslandWidget { get; set; } = "media";       // widget shown when the capsule opens
    public List<TimerEntry> IslandTimers { get; set; } = new();       // running limit timers
    public string Language { get; set; } = "auto";      // auto | ru | en
    public string UiTheme { get; set; } = "dark";      // dark | light | system
    public string UiScale { get; set; } = "medium";    // tiny 0.75 | small 0.9 | medium 1.0 | large 1.15 (windows, settings, island)
    public bool DuckAdopted { get; set; } = false;     // the rubber duck was taken out of her advent box and lives on the taskbar
    public bool DuckShown { get; set; } = true;        // she may stand on the taskbar
    public bool DuckHat { get; set; } = false;         // Santa hat
    public bool DuckScarf { get; set; } = false;
    public bool AutoUpdate { get; set; } = true;
    public bool BetaChannel { get; set; } = false;     // offer beta versions (-beta and X.Y.5, see docs/ZTV.en.md)
    public string UpdateMode { get; set; } = "partial";   // partial = only changed files, full = everything
    public string ReportMode { get; set; } = "off";       // off | ask (opens a ready GitHub issue) | auto (posts to ReportEndpoint)
    public string ReportEndpoint { get; set; } = "";      // your own relay that creates the issue; never put a GitHub token in the app
    public string UpdateRepo { get; set; } = "";          // "owner/repo" on GitHub; empty = Updater.DefaultRepo
}

/// <summary>One switch, shown both as a tile in the flyout panel and as a checkbox in the classic window.</summary>
public sealed record Opt(string TitleRu, string HintRu, string Glyph, Func<bool> Get, Action<bool> Set)
{
    public string Title => Loc.T(TitleRu);   // translated when read, so the language can change at run time
    public string Hint => Loc.T(HintRu);
}

static class Settings
{
    public static SettingsData D = new();
    public static event Action? Changed;

    static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Clawd", "settings.json");

    public static void Load()
    {
        try { if (File.Exists(FilePath)) D = JsonSerializer.Deserialize<SettingsData>(File.ReadAllText(FilePath)) ?? new(); }
        catch { try { File.Copy(FilePath, FilePath + ".bad", true); } catch { } D = new(); }   // keep the broken file instead of silently losing it
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            Io.WriteAtomic(FilePath, JsonSerializer.Serialize(D, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex0) { Diag.Warn(ex0); }
        Changed?.Invoke();
    }

    static readonly Opt[] BaseOptions =
    {
        new("Новый год", "Гирлянда на столбиках, шапка и шарф, снег на панели", "🎄", () => D.NewYear, v => { D.NewYear = v; Save(); }),
        new("Лёд и снег", "Скользит по льду и лепит из снега", "❄", () => D.IceAndSnow, v => { D.IceAndSnow = v; Save(); }),
        new("Зекс", "Паучок Зекс Баг-младший иногда заходит в гости", "🕷", () => D.Zex, v => { D.Zex = v; Save(); }),
        new("Уточка", "Резиновая уточка на панели (поселяется после коробки 3 декабря)", "🦆", () => D.DuckShown, v => { D.DuckShown = v; Save(); }),
        new("Мама / папа", "Клавд называет тебя мамой или папой. Выключи, если это неприятно", "💬",
            () => D.AddressOwner, v => { D.AddressOwner = v; Save(); if (v && !NY.OwnerSet) NY.AskOwner(); }),
        new("Просит помощи", "Просит помочь одеться и надеть варежки", "🧤", () => D.AskForHelp, v => { D.AskForHelp = v; Save(); }),
        new("Своя квартира", "Спит и ест дома. Выключено: спит на панели, как раньше", "🏠", () => D.HomeLife, v => { D.HomeLife = v; Save(); }),
        new("Панель у меню Пуск", "Панель Клавда слева от меню Пуск, как «Связь с телефоном»", "🪟", () => D.StartPanel, v => { D.StartPanel = v; Save(); }),
        new("Ручка настроек", "«Остров» сверху или линия у края: нажми или потяни, и откроется панель", "▬", () => D.Panel, v => { D.Panel = v; Save(); }),
    };

    /// <summary>The tiles of the panels. "Autostart" exists only on Linux (Windows has it in the installer).</summary>
    public static readonly Opt[] Options = BaseOptions
        .Concat(OperatingSystem.IsLinux() ? new[] { new Opt("Автозапуск", "Запускать Clawd при входе в систему", "⏻", () => Autostart.IsOn, v => Autostart.Set(v)) } : Array.Empty<Opt>())
        .ToArray();

    /// <summary>"Just runs around": everything optional is switched off.</summary>
    public static void Minimal()
    {
        D.NewYear = D.IceAndSnow = D.Zex = D.AddressOwner = D.AskForHelp = D.HomeLife = false;
        Save();
    }
}
