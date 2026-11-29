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
    public bool Panel { get; set; } = true;            // the quick-settings handle at the right edge
    public bool AutoUpdate { get; set; } = true;
    public bool BetaChannel { get; set; } = false;     // offer beta versions (-beta and X.Y.5, see docs/ZTV.md)
    public string UpdateMode { get; set; } = "partial";   // partial = only changed files, full = everything
    public string ReportMode { get; set; } = "off";       // off | ask (opens a ready GitHub issue) | auto (posts to ReportEndpoint)
    public string ReportEndpoint { get; set; } = "";      // your own relay that creates the issue; never put a GitHub token in the app
    public string UpdateRepo { get; set; } = "";          // "owner/repo" on GitHub; empty = Updater.DefaultRepo
}

/// <summary>One switch, shown both as a tile in the flyout panel and as a checkbox in the classic window.</summary>
public sealed record Opt(string Title, string Hint, string Glyph, Func<bool> Get, Action<bool> Set);

static class Settings
{
    public static SettingsData D = new();
    public static event Action? Changed;

    static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Clawd", "settings.json");

    public static void Load()
    {
        try { if (File.Exists(FilePath)) D = JsonSerializer.Deserialize<SettingsData>(File.ReadAllText(FilePath)) ?? new(); }
        catch { D = new(); }
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(D, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
        Changed?.Invoke();
    }

    public static readonly Opt[] Options =
    {
        new("Новый год", "Гирлянда на столбиках, шапка и шарф, снег на панели", "🎄", () => D.NewYear, v => { D.NewYear = v; Save(); }),
        new("Лёд и снег", "Скользит по льду и лепит из снега", "❄", () => D.IceAndSnow, v => { D.IceAndSnow = v; Save(); }),
        new("Зекс", "Паучок Зекс Баг-младший иногда заходит в гости", "🕷", () => D.Zex, v => { D.Zex = v; Save(); }),
        new("Мама / папа", "Клавд называет тебя мамой или папой. Выключи, если это неприятно", "💬",
            () => D.AddressOwner, v => { D.AddressOwner = v; Save(); if (v && !NY.OwnerSet) NY.AskOwner(); }),
        new("Просит помощи", "Просит помочь одеться и надеть варежки", "🧤", () => D.AskForHelp, v => { D.AskForHelp = v; Save(); }),
        new("Своя квартира", "Спит и ест дома. Выключено: спит на панели, как раньше", "🏠", () => D.HomeLife, v => { D.HomeLife = v; Save(); }),
        new("Панель у меню Пуск", "Панель Клавда слева от меню Пуск, как «Связь с телефоном»", "🪟", () => D.StartPanel, v => { D.StartPanel = v; Save(); }),
        new("Язычок справа", "Язычок быстрых настроек у правого края экрана", "▤", () => D.Panel, v => { D.Panel = v; Save(); }),
    };

    /// <summary>"Just runs around": everything optional is switched off.</summary>
    public static void Minimal()
    {
        D.NewYear = D.IceAndSnow = D.Zex = D.AddressOwner = D.AskForHelp = D.HomeLife = false;
        Save();
    }
}
