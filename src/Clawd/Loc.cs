using System.Globalization;
using System.Runtime.InteropServices;

namespace Clawd;

/// <summary>
/// Languages. The Russian text in the code is the key: Loc.T("Настройки") gives the English text from LocEn.cs when English is on
/// (and the same Russian text when there is no translation). Language: "auto" follows the system (Russian system -> Russian, anything else -> English).
/// </summary>
static class Loc
{
    [DllImport("kernel32.dll")] static extern ushort GetUserDefaultUILanguage();

    static bool IsSystemRussian()
    {
        var iso = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        if (iso != "iv" && !string.IsNullOrEmpty(iso)) return iso == "ru";
        // With InvariantGlobalization=true CurrentUICulture is "iv", so check OS locale directly
        if (OperatingSystem.IsWindows())
        {
            try { return (GetUserDefaultUILanguage() & 0x3FF) == 0x19; }   // LANG_RUSSIAN
            catch { return false; }
        }
        var env = Environment.GetEnvironmentVariable("LC_ALL")
               ?? Environment.GetEnvironmentVariable("LC_MESSAGES")
               ?? Environment.GetEnvironmentVariable("LANG")
               ?? "";
        return env.StartsWith("ru", StringComparison.OrdinalIgnoreCase);
    }

    public static string Lang
    {
        get
        {
            string s;
            try { s = Settings.D?.Language ?? "auto"; } catch { s = "auto"; }
            if (s == "ru" || s == "en") return s;
            return IsSystemRussian() ? "ru" : "en";
        }
    }

    public static bool En => Lang == "en";

    public static string T(string ru) => En && LocEn.Map.TryGetValue(ru, out var en) ? en : ru;

    /// <summary>Loc.F("Вышла версия {0}", tag): translates the format string, then fills it in.</summary>
    public static string F(string ru, params object?[] args) => string.Format(CultureInfo.CurrentCulture, T(ru), args);
}
