using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Avalonia.Media;

namespace Clawd;

/// <summary>
/// Mods without any code. A mod is a folder in the "mods" folder next to Clawd's settings
/// (Windows: %LOCALAPPDATA%\Clawd\mods, Linux: ~/.local/share/Clawd/mods) with a mod.json inside.
/// A mod can add mascots (boxes in the corner) and recolour Clawd. Folders starting with "_" are ignored.
/// A broken mod is skipped and explained in mods/_log.txt: it can never crash Clawd. Mods are data only, they cannot run code.
/// Make them with tools/mod-maker.html; the format is described in docs/MODS.en.md.
/// </summary>
static class Mods
{
    public sealed record ModMascot(string Mod, Art Art, int Month, int Day);

    public static readonly List<ModMascot> Mascots = new();
    static readonly StringBuilder log = new();
    static bool loaded;
    const int MaxFile = 64 * 1024, MaxMods = 50, MaxMascots = 12;
    /// <summary>Version of the mod.json format this Clawd understands. Mods say "format": N; a newer N is loaded as far as possible.</summary>
    public const int FormatVersion = 1;
    static string? skinOwner;
    static readonly HashSet<string> ids = new(StringComparer.OrdinalIgnoreCase), mascotNames = new(StringComparer.OrdinalIgnoreCase);
    static readonly Regex PalTok = new(@"^[A-Za-z0-9]=[0-9A-Fa-f]{6}$");
    static readonly Regex Hex = new(@"^#?[0-9A-Fa-f]{6}$");

    public static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Clawd", "mods");
    // Three tiers, three folders (see docs/MODS.en.md). Only "pictures" (data) is loaded; the others are reserved and NEVER executed here.
    public static string PicturesDir => Path.Combine(Dir, "pictures");   // tier 1: pictures + mod.json, no code
    public static string ScriptsDir => Path.Combine(Dir, "scripts");     // tier 2: sandboxed scripts (not supported yet)
    public static string CodeDir => Path.Combine(Dir, "code");           // tier 3: full C# mods (only ever from an approved, signed list; not run by this version)
    static readonly string[] Reserved = { "pictures", "scripts", "code" };
    static string GuardFile => Path.Combine(Dir, "_loading.lock");

    static bool IsLink(string path)
    {
        try { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0; } catch { return true; }
    }

    /// <summary>Names and texts from mods: no control characters, at most 40 characters.</summary>
    static string Clean(string? s, string fallback)
    {
        var t = new string((s ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (t.Length > 40) t = t[..40];
        return t.Length == 0 ? fallback : t;
    }

    /// <summary>Called when Clawd has run fine for a while (or exits normally): the next start may load mods again.</summary>
    static void MarkStable() { try { File.Delete(GuardFile); } catch { } }
    static void Log(string s) => log.AppendLine(s);

    public static void OpenFolder()
    {
        try { Load(); Process.Start(new ProcessStartInfo(Dir) { UseShellExecute = true }); } catch (Exception ex0) { Diag.Warn(ex0); }
    }

    /// <summary>Reads every mod once (safe to call many times).</summary>
    public static void Load()
    {
        if (loaded) return;
        loaded = true;
        try
        {
            Directory.CreateDirectory(Dir);
            foreach (var t in new[] { PicturesDir, ScriptsDir, CodeDir }) Directory.CreateDirectory(t);
            WriteExample();
            if (!Settings.D.ModsEnabled) { Log(Loc.T("Моды выключены в настройках (ModsEnabled).")); goto done; }
            // crash guard: if the last start died while mods were active, load none this time (then the lock is removed)
            if (File.Exists(GuardFile))
            {
                MarkStable();
                Log(Loc.T("Прошлый запуск закончился сбоем: моды в этот раз выключены. Убери подозрительный мод и перезапусти Clawd."));
                goto done;
            }
            File.WriteAllText(GuardFile, DateTime.UtcNow.ToString("u"));
            AppDomain.CurrentDomain.ProcessExit += (_, _) => MarkStable();
            _ = Task.Delay(30_000).ContinueWith(_ => MarkStable());
            int n = 0;
            var dirs = Directory.GetDirectories(Dir).Where(x => !Reserved.Contains(Path.GetFileName(x), StringComparer.OrdinalIgnoreCase))   // old place: mods/<mod>
                .Concat(Directory.GetDirectories(PicturesDir)).OrderBy(x => x, StringComparer.OrdinalIgnoreCase);
            foreach (var d in dirs)
            {
                var folder = Path.GetFileName(d);
                if (folder.StartsWith('_') || folder.StartsWith('.')) continue;
                if (IsLink(d)) { Log(Loc.F("[{0}] ссылки (symlink) в модах не читаются, пропущено.", folder)); continue; }
                if (++n > MaxMods) { Log(Loc.F("Слишком много модов, лишние пропущены (максимум {0}).", MaxMods)); break; }
                LoadMod(d, folder);
            }
            foreach (var d in Directory.GetDirectories(ScriptsDir)) Log(Loc.F("[{0}] сценарии пока не поддерживаются, пропущено.", Path.GetFileName(d)));
            foreach (var d in Directory.GetDirectories(CodeDir)) Log(Loc.F("[{0}] C#-моды эта версия Clawd не запускает, пропущено.", Path.GetFileName(d)));
            Log(Loc.F("Готово: модов {0}, талисманов {1}.", n, Mascots.Count));
        }
        catch (Exception e) { Log(Loc.T("Ошибка: ") + e.Message); }
        done:
        try { File.WriteAllText(Path.Combine(Dir, "_log.txt"), log.ToString()); } catch (Exception ex0) { Diag.Warn(ex0); }
    }

    static void LoadMod(string dir, string folder)
    {
        var path = Path.Combine(dir, "mod.json");
        if (!File.Exists(path)) { Log(Loc.F("[{0}] нет файла mod.json, пропущено.", folder)); return; }
        if (IsLink(path)) { Log(Loc.F("[{0}] ссылки (symlink) в модах не читаются, пропущено.", folder)); return; }
        try
        {
            if (new FileInfo(path).Length > MaxFile) throw new Exception(Loc.T("файл mod.json больше 64 КБ"));
            using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            var root = doc.RootElement;
            var mod = Clean(Str(root, "name"), folder);
            if (!root.TryGetProperty("format", out _)) Log(Loc.F("[{0}] нет поля \"format\": считаю, что формат 1 (добавь \"format\": 1).", mod));
            else if (Num(root, "format", 1, 1, 1000) > FormatVersion) Log(Loc.F("[{0}] мод сделан для более нового Clawd (формат {1}): часть возможностей будет пропущена, обнови Clawd.", mod, Num(root, "format", 1, 1, 1000)));
            var id = Str(root, "id");
            if (id == null) Log(Loc.F("[{0}] нет поля \"id\" (понадобится для списка модов, добавь, например, \"id\": \"moy-mod\").", mod));
            else if (!ids.Add(id)) Log(Loc.F("[{0}] id «{1}» уже есть у другого мода: пока работает, но в будущем мод с повторным id пропускается.", mod, id));
            int ok = 0;
            if (root.TryGetProperty("mascots", out var ms) && ms.ValueKind == JsonValueKind.Array)
                foreach (var m in ms.EnumerateArray())
                {
                    if (ok >= MaxMascots) { Log(Loc.F("[{0}] талисманов больше {1}, лишние пропущены.", mod, MaxMascots)); break; }
                    try { Mascots.Add(ParseMascot(mod, m)); ok++; }
                    catch (Exception e) { Log(Loc.F("[{0}] талисман пропущен: {1}", mod, e.Message)); }
                }
            if (root.TryGetProperty("clawd", out var cl))
            {
                if (skinOwner != null) Log(Loc.F("[{0}] цвет Клавда пропущен: его уже перекрасил мод «{1}» (работает только один, побеждает первый по алфавиту папок).", mod, skinOwner));
                else
                {
                    try { ApplySkin(cl); skinOwner = mod; Log(Loc.F("[{0}] Клавд перекрашен.", mod)); }
                    catch (Exception e) { Log(Loc.F("[{0}] цвет Клавда пропущен: {1}", mod, e.Message)); }
                }
            }
            Log(Loc.F("[{0}] загружено талисманов: {1}.", mod, ok));
        }
        catch (Exception e) { Log(Loc.F("[{0}] не удалось прочитать mod.json: {1}", folder, e.Message)); }
    }

    static ModMascot ParseMascot(string mod, JsonElement m)
    {
        var name = Clean(Str(m, "name"), Loc.T("Мод"));
        var palette = Str(m, "palette") ?? "";
        if (!mascotNames.Add(name)) Log(Loc.F("[{0}] талисман «{1}»: такое имя уже есть у другого талисмана.", mod, name));
        if (!m.TryGetProperty("rows", out var r) || r.ValueKind != JsonValueKind.Array) throw new Exception(Loc.F("«{0}»: нет строк rows.", name));
        var rows = r.EnumerateArray().Select(x => x.GetString() ?? "").ToArray();
        if (rows.Length is < 3 or > 16) throw new Exception(Loc.F("«{0}»: строк картинки должно быть от 3 до 16, а их {1}.", name, rows.Length));
        int w = rows.Max(x => x.Length);
        if (w is < 3 or > 16) throw new Exception(Loc.F("«{0}»: ширина картинки должна быть от 3 до 16, а она {1}.", name, w));
        for (int i = 0; i < rows.Length; i++) rows[i] = rows[i].PadRight(w, '.');

        var known = new HashSet<char> { '.', 'K', 'W' };
        foreach (var tok in palette.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!PalTok.IsMatch(tok)) throw new Exception(Loc.F("«{0}»: в palette «{1}» написано неверно, нужно вида G=3FA34D (буква, знак равно, 6 символов цвета).", name, tok));
            known.Add(tok[0]);
        }
        var unknown = rows.SelectMany(x => x).Where(ch => !known.Contains(ch)).Distinct().ToArray();
        if (unknown.Length > 0) Log(Loc.F("[{0}] «{1}»: в картинке есть буквы без цвета ({2}), они будут прозрачными.", mod, name, string.Concat(unknown)));

        var art = new Art(name, palette, rows)
        {
            Amp = Num(m, "amp", 100, 10, 300),
            Spd = Num(m, "speed", 0.6, 0.1, 3),
            Hop = Num(m, "hop", 0, 0, 12),
            HopHz = Num(m, "hopHz", 1.5, 0.3, 6),
            Bob = Num(m, "bob", 0, 0, 8),
            Tilt = Num(m, "tilt", 0, 0, 0.8),
            Lift = Num(m, "lift", 0, 0, 12),
            Arms = (int)Num(m, "arms", 0, 0, 2),
            Wig = (int)Num(m, "wig", -1, -1, 15),
            EyeX = (int)Num(m, "eyeX", -1, -1, 15),
            EyeY = (int)Num(m, "eyeY", -1, -1, 15),
            NoFlip = m.TryGetProperty("noFlip", out var nf) && nf.ValueKind == JsonValueKind.True,
        };
        var fx = Str(m, "effect");
        if (fx != null)
        {
            if (Enum.TryParse<Fx>(fx, true, out var f)) art.Fx = f;
            else Log(Loc.F("[{0}] «{1}»: неизвестный effect «{2}», будет без эффекта.", mod, name, fx));
        }

        int month = 1, day = 1;   // no date = available right away
        if (m.TryGetProperty("month", out _) || m.TryGetProperty("day", out _))
        {
            month = (int)Num(m, "month", 12, 1, 12);
            day = (int)Num(m, "day", 1, 1, 31);
            if (day > DateTime.DaysInMonth(2023, month)) throw new Exception(Loc.F("«{0}»: в {1}-м месяце нет {2}-го числа.", name, month, day));
        }
        return new ModMascot(mod, art, month, day);
    }

    static void ApplySkin(JsonElement cl)
    {
        var body = Str(cl, "body");
        if (body == null || !Hex.IsMatch(body)) throw new Exception(Loc.T("clawd.body должен быть цветом вида #4C6EF5."));
        var c = Color.Parse(Norm(body));
        var dk = Str(cl, "dark");
        var d = dk != null && Hex.IsMatch(dk) ? Color.Parse(Norm(dk)) : Color.FromRgb((byte)(c.R * 0.88), (byte)(c.G * 0.88), (byte)(c.B * 0.88));
        Sprites.Orange = new SolidColorBrush(c);
        Sprites.OrangeDark = new SolidColorBrush(d);
    }

    static string Norm(string hex) => hex.StartsWith('#') ? hex : "#" + hex;
    static string? Str(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    static double Num(JsonElement e, string k, double def, double lo, double hi) =>
        e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? Math.Clamp(v.GetDouble(), lo, hi) : def;

    /// <summary>Puts a ready-to-copy example into mods/_example (ignored by Clawd because of the "_").</summary>
    static void WriteExample()
    {
        var d = Path.Combine(Dir, "_example");
        if (Directory.Exists(d)) return;
        Directory.CreateDirectory(d);
        File.WriteAllText(Path.Combine(d, "mod.json"), """
{
  "format": 1,
  "id": "example.cactus",
  "name": "Пример: кактус",
  "version": "1.0.0",
  "author": "Zx1",
  "mascots": [
    {
      "name": "Кактус",
      "palette": "G=3FA34D D=2B7A35 P=FF6FA3",
      "rows": [
        "....PPPP....",
        "....PPPP....",
        ".....GG.....",
        "GG..GGGG..GG",
        "GG..GKGK..GG",
        "GGGGGGGGGGGG",
        "....GGGG....",
        "....GDDG....",
        "....GGGG...."
      ],
      "amp": 90,
      "speed": 0.5,
      "hop": 3,
      "effect": "Wave"
    }
  ],
  "clawd": { "body": "#4C6EF5", "dark": "#3B5BDB" }
}
""");
        File.WriteAllText(Path.Combine(d, Loc.T("ПРОЧТИ-МЕНЯ.txt")),
            Loc.T("Это пример мода. Папки, которые начинаются с _, Clawd не читает.\r\n") +
            Loc.T("Чтобы мод заработал: скопируй эту папку, убери _ из названия, открой mod.json и поменяй что хочешь.\r\n") +
            Loc.T("Если убрать строку \"clawd\" (и запятую перед ней), Клавд останется оранжевым.\r\n") +
            Loc.T("Перезапусти Clawd. Если что-то не так, смотри файл _log.txt в папке модов.\r\n") +
            Loc.T("Проще всего делать моды в tools/mod-maker.html: рисуешь пиксели, нажимаешь кнопку, получаешь mod.json.\r\n"), Encoding.UTF8);
    }
}
