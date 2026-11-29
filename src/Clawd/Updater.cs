using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Avalonia.Threading;

namespace Clawd;

public sealed class ManifestFile
{
    public string Path { get; set; } = "";     // relative to the install folder, with /
    public string Sha256 { get; set; } = "";
    public long Size { get; set; }
    public string Asset { get; set; } = "";    // name of the file among the release assets (partial update)
}

public sealed class Manifest
{
    public string Version { get; set; } = "";
    public string Zip { get; set; } = "";      // name of the full package among the release assets (full update)
    public List<ManifestFile> Files { get; set; } = new();
}

/// <summary>
/// Updates and repair through GitHub Releases. Each release carries: manifest.json (version + SHA-256 of every file),
/// the full package (zip) and every file as a separate asset. User data lives in %LOCALAPPDATA%\Clawd and is never touched.
/// partial: only the files that differ from the manifest; full: everything; repair: re-downloads missing or damaged files.
/// </summary>
static class Updater
{
    public const string DefaultRepo = "OWNER/Clawd";   // set the real "owner/repo" here (or UpdateRepo in settings.json)

    static readonly HttpClient Http = MakeHttp();
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, WriteIndented = true };

    public static string Status = "";
    public static bool PendingRestart, Busy;
    public static event Action? StatusChanged;

    static HttpClient MakeHttp()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("Clawd-Updater");
        h.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return h;
    }

    static void Say(string s) { Status = s; Dispatcher.UIThread.Post(() => StatusChanged?.Invoke()); }

    static string Repo => string.IsNullOrWhiteSpace(Settings.D.UpdateRepo) ? DefaultRepo : Settings.D.UpdateRepo;
    public static string RepoName => Repo;
    public static bool RepoSet => Repo != DefaultRepo;
    static string InstallDir => Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;
    static string ManifestPath => Path.Combine(InstallDir, "manifest.json");
    static string Staging => Path.Combine(InstallDir, ".update");
    static bool Installed => File.Exists(ManifestPath) && string.Equals(Path.GetFileName(Environment.ProcessPath), "Clawd.exe", StringComparison.OrdinalIgnoreCase);

    public static string CurrentVersion
    {
        get
        {
            var v = typeof(Updater).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
            int plus = v.IndexOf('+');
            return plus >= 0 ? v[..plus] : v;
        }
    }

    // ---- versions ----
    static (Version core, string pre) Parse(string v)
    {
        v = v.TrimStart('v', 'V');
        int plus = v.IndexOf('+'); if (plus >= 0) v = v[..plus];
        string pre = ""; int dash = v.IndexOf('-');
        if (dash >= 0) { pre = v[(dash + 1)..]; v = v[..dash]; }
        return (Version.TryParse(v, out var c) ? c : new Version(0, 0), pre);
    }

    static int Compare(string a, string b)
    {
        var (ca, pa) = Parse(a); var (cb, pb) = Parse(b);
        int c = ca.CompareTo(cb);
        if (c != 0) return c;
        if (pa == pb) return 0;
        if (pa == "") return 1;
        if (pb == "") return -1;
        return string.CompareOrdinal(pa, pb);
    }

    /// <summary>ZTV (docs/ZTV.md): "-beta" and X.Y.5 are betas; X.Y.0 without a suffix is a full version.</summary>
    static bool IsBeta(string v)
    {
        var (core, pre) = Parse(v);
        return pre != "" || core.Build == 5;
    }

    /// <summary>Betas are offered only to those who are on a beta themselves or have switched the beta channel on.</summary>
    static bool Allowed(string tag) => !IsBeta(tag) || Settings.D.BetaChannel || IsBeta(CurrentVersion);

    // ---- GitHub ----
    sealed record Release(string Tag, Dictionary<string, string> Assets);

    static async Task<List<Release>> ReleasesAsync()
    {
        var json = await Http.GetStringAsync($"https://api.github.com/repos/{Repo}/releases?per_page=10");
        using var doc = JsonDocument.Parse(json);
        var list = new List<Release>();
        foreach (var r in doc.RootElement.EnumerateArray())
        {
            if (r.GetProperty("draft").GetBoolean()) continue;
            var assets = new Dictionary<string, string>();
            foreach (var a in r.GetProperty("assets").EnumerateArray())
                assets[a.GetProperty("name").GetString() ?? ""] = a.GetProperty("browser_download_url").GetString() ?? "";
            list.Add(new Release(r.GetProperty("tag_name").GetString() ?? "", assets));
        }
        return list;
    }

    static async Task<Manifest?> ManifestOfAsync(Release rel)
    {
        if (!rel.Assets.TryGetValue("manifest.json", out var url)) return null;
        return JsonSerializer.Deserialize<Manifest>(await Http.GetStringAsync(url), Json);
    }

    static Manifest? LoadLocal()
    {
        try { return JsonSerializer.Deserialize<Manifest>(File.ReadAllText(ManifestPath), Json); } catch { return null; }
    }

    static async Task DownloadAsync(string url, string dest)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        using var s = await Http.GetStreamAsync(url);
        using var f = File.Create(dest);
        await s.CopyToAsync(f);
    }

    static string Sha(string path)
    {
        using var s = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(s)).ToLowerInvariant();
    }

    static string Full(string rel) => Path.Combine(InstallDir, rel.Replace('/', Path.DirectorySeparatorChar));
    static bool IsUserData(string rel) => rel.StartsWith("userdata/", StringComparison.OrdinalIgnoreCase);

    /// <summary>A running exe cannot be overwritten, but it can be renamed: the old file is removed on the next start.</summary>
    static void Swap(string dst, string tmp)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
        if (File.Exists(dst))
        {
            var old = dst + ".old";
            try { File.Delete(old); } catch { }
            File.Move(dst, old);
        }
        File.Move(tmp, dst);
    }

    static async Task FetchFileAsync(Release rel, ManifestFile f)
    {
        string name = string.IsNullOrEmpty(f.Asset) ? f.Path.Replace('/', '_') : f.Asset;
        if (!rel.Assets.TryGetValue(name, out var url)) throw new Exception("в релизе нет файла " + name);
        var tmp = Path.Combine(Staging, name + ".new");
        await DownloadAsync(url, tmp);
        if (!string.IsNullOrEmpty(f.Sha256) && Sha(tmp) != f.Sha256) { File.Delete(tmp); throw new Exception("файл " + f.Path + " скачался повреждённым"); }
        Swap(Full(f.Path), tmp);
    }

    // ---- update ----
    public static async Task CheckAndApplyAsync(bool silent = false)
    {
        if (Busy) return;
        Busy = true;
        try
        {
            if (!Installed) { if (!silent) Say("Обновление работает только в установленной версии (нет manifest.json)."); return; }
            if (Repo == DefaultRepo) { if (!silent) Say("Не задан репозиторий обновлений: впиши UpdateRepo в settings.json."); return; }
            Say("Проверяю обновления…");
            var releases = await ReleasesAsync();
            var rel = releases.Where(r => Allowed(r.Tag)).OrderByDescending(r => r.Tag, Comparer<string>.Create(Compare)).FirstOrDefault();
            if (rel == null) { Say("Релизов пока нет."); return; }
            if (Compare(rel.Tag, CurrentVersion) <= 0) { Say("У тебя последняя версия (" + CurrentVersion + ")."); return; }
            var man = await ManifestOfAsync(rel);
            if (man == null) { Say("В релизе " + rel.Tag + " нет manifest.json."); return; }
            Say("Скачиваю " + rel.Tag + "…");
            if (Settings.D.UpdateMode == "full") await ApplyFullAsync(rel, man); else await ApplyPartialAsync(rel, man);
            File.WriteAllText(ManifestPath, JsonSerializer.Serialize(man, Json));
            PendingRestart = true;
            Say("Обновлено до " + rel.Tag + ". Перезапусти Clawd, чтобы применить.");
        }
        catch (Exception e) { Say("Ошибка обновления: " + e.Message); }
        finally { Busy = false; try { if (Directory.Exists(Staging)) Directory.Delete(Staging, true); } catch { } }
    }

    static async Task ApplyPartialAsync(Release rel, Manifest man)
    {
        int n = 0;
        foreach (var f in man.Files.Where(f => !IsUserData(f.Path)))
        {
            var path = Full(f.Path);
            if (File.Exists(path) && Sha(path) == f.Sha256) continue;   // unchanged
            Say($"Скачиваю {f.Path}…");
            await FetchFileAsync(rel, f); n++;
        }
        RemoveObsolete(man);
        Say($"Обновлено файлов: {n}.");
    }

    static async Task ApplyFullAsync(Release rel, Manifest man)
    {
        string zipName = string.IsNullOrEmpty(man.Zip) ? rel.Assets.Keys.FirstOrDefault(k => k.EndsWith(".zip")) ?? "" : man.Zip;
        if (!rel.Assets.TryGetValue(zipName, out var url)) throw new Exception("в релизе нет полного пакета");
        var zip = Path.Combine(Staging, "full.zip"); var dir = Path.Combine(Staging, "full");
        await DownloadAsync(url, zip);
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        ZipFile.ExtractToDirectory(zip, dir);
        foreach (var file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
        {
            var rel2 = Path.GetRelativePath(dir, file).Replace('\\', '/');
            if (IsUserData(rel2) || rel2.Equals("manifest.json", StringComparison.OrdinalIgnoreCase)) continue;
            var m = man.Files.FirstOrDefault(x => x.Path == rel2);
            if (m != null && !string.IsNullOrEmpty(m.Sha256) && Sha(file) != m.Sha256) throw new Exception("в пакете повреждён файл " + rel2);
            Swap(Full(rel2), file);
        }
        RemoveObsolete(man);
    }

    /// <summary>Files of the old version that the new one does not have any more.</summary>
    static void RemoveObsolete(Manifest man)
    {
        var old = LoadLocal();
        if (old == null) return;
        foreach (var f in old.Files)
            if (!IsUserData(f.Path) && man.Files.All(x => x.Path != f.Path))
                try { if (File.Exists(Full(f.Path))) File.Move(Full(f.Path), Full(f.Path) + ".old", true); } catch { }
    }

    // ---- repair ----
    static List<ManifestFile> Damaged(Manifest m, bool deep) =>
        m.Files.Where(f => !IsUserData(f.Path)).Where(f =>
        {
            var p = Full(f.Path);
            if (!File.Exists(p)) return true;
            if (new FileInfo(p).Length != f.Size) return true;
            return deep && Sha(p) != f.Sha256;
        }).ToList();

    public static async Task RepairAsync(bool deep = true)
    {
        if (Busy) return;
        Busy = true;
        try
        {
            if (!Installed) { Say("Проверка файлов работает только в установленной версии (нет manifest.json)."); return; }
            var local = LoadLocal();
            if (local == null) { Say("manifest.json повреждён: переустанови Clawd установщиком."); return; }
            Say("Проверяю файлы…");
            var bad = await Task.Run(() => Damaged(local, deep));
            if (bad.Count == 0) { Say($"Все файлы целы ({local.Files.Count})."); return; }
            if (Repo == DefaultRepo) { Say($"Повреждено файлов: {bad.Count}, но не задан репозиторий (UpdateRepo в settings.json)."); return; }
            var rel = (await ReleasesAsync()).FirstOrDefault(r => Compare(r.Tag, local.Version) == 0)
                      ?? (await ReleasesAsync()).OrderByDescending(r => r.Tag, Comparer<string>.Create(Compare)).FirstOrDefault();
            if (rel == null) { Say("Не нашёл релиз, из которого можно восстановить файлы."); return; }
            foreach (var f in bad) { Say($"Восстанавливаю {f.Path}…"); await FetchFileAsync(rel, f); }
            PendingRestart = true;
            Say($"Восстановлено файлов: {bad.Count}. Перезапусти Clawd.");
        }
        catch (Exception e) { Say("Ошибка восстановления: " + e.Message); }
        finally { Busy = false; try { if (Directory.Exists(Staging)) Directory.Delete(Staging, true); } catch { } }
    }

    public static void Restart()
    {
        try
        {
            if (OperatingSystem.IsWindows() && Environment.ProcessPath != null)
                Process.Start(new ProcessStartInfo("cmd.exe", $"/c ping 127.0.0.1 -n 3 >nul & start \"\" \"{Environment.ProcessPath}\"") { CreateNoWindow = true, UseShellExecute = false });
        }
        catch { }
        Environment.Exit(0);
    }

    /// <summary>On start: removes leftovers of the last update; after 30 s quietly checks the files and looks for a new version (every 6 hours).</summary>
    public static void Start()
    {
        try { foreach (var f in Directory.EnumerateFiles(InstallDir, "*.old", SearchOption.AllDirectories)) try { File.Delete(f); } catch { } } catch { }
        try { if (Directory.Exists(Staging)) Directory.Delete(Staging, true); } catch { }
        var tm = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        tm.Tick += async (_, _) =>
        {
            tm.Interval = TimeSpan.FromHours(6);
            if (!Settings.D.AutoUpdate || !Installed) return;
            await RepairAsync(false);
            await CheckAndApplyAsync(true);
        };
        tm.Start();
    }
}
