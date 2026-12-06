using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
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
    // "Clawd.exe" on Windows, "Clawd" on Linux
    static bool Installed => File.Exists(ManifestPath) && string.Equals(Path.GetFileNameWithoutExtension(Environment.ProcessPath), "Clawd", StringComparison.OrdinalIgnoreCase);
    /// <summary>Files are replaced in place only for the Windows installer build (it ships manifest.json). Elsewhere Clawd only tells that a new version is out.</summary>
    static bool CanSelfUpdate => OperatingSystem.IsWindows() && Installed;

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

    /// <summary>"0.2" in v0.2.0-0.2 is a patch revision of 0.2.0 (newer than plain 0.2.0, not a beta); "beta" is a pre-release (older than plain).</summary>
    static bool IsRevision(string pre) => pre.Length > 0 && char.IsDigit(pre[0]) && pre.All(ch => char.IsDigit(ch) || ch == '.');
    static int Rank(string pre) => pre == "" ? 0 : IsRevision(pre) ? 1 : -1;
    static Version Rev(string s) => Version.TryParse(s.Contains('.') ? s : s + ".0", out var v) ? v : new Version(0, 0);

    static int Compare(string a, string b)
    {
        var (ca, pa) = Parse(a); var (cb, pb) = Parse(b);
        int c = ca.CompareTo(cb);
        if (c != 0) return c;
        int ra = Rank(pa), rb = Rank(pb);
        if (ra != rb) return ra.CompareTo(rb);
        if (ra == 1) return Rev(pa).CompareTo(Rev(pb));
        return string.CompareOrdinal(pa, pb);
    }

    /// <summary>ZTV (docs/ZTV.en.md): "-beta" and X.Y.5 are betas; X.Y.0 without a suffix is a full version.</summary>
    static bool IsBeta(string v)
    {
        var (core, pre) = Parse(v);
        return (pre != "" && !IsRevision(pre)) || core.Build == 5;
    }

    /// <summary>Betas are offered only to those who are on a beta themselves or have switched the beta channel on.</summary>
    static bool Allowed(string tag) => !IsBeta(tag) || Settings.D.BetaChannel || IsBeta(CurrentVersion);

    // ---- GitHub ----
    sealed record Release(string Tag, Dictionary<string, string> Assets, string Url);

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
            list.Add(new Release(r.GetProperty("tag_name").GetString() ?? "", assets, r.TryGetProperty("html_url", out var hu) ? hu.GetString() ?? "" : ""));
        }
        return list;
    }

    static async Task<Manifest?> ManifestOfAsync(Release rel)
    {
        // x64 keeps the original asset names (so installed 0.2.0 keeps updating); other architectures use manifest-<arch>.json
        var asset = System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture == System.Runtime.InteropServices.Architecture.X86 ? "manifest-x86.json" : "manifest.json";
        if (!rel.Assets.TryGetValue(asset, out var url)) return null;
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

    /// <summary>A path from the manifest must stay inside the install folder (no "..", no absolute paths).</summary>
    static string Full(string rel)
    {
        var root = Path.GetFullPath(InstallDir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var p = Path.GetFullPath(Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar)));
        if (!p.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException(Loc.T("недопустимый путь в манифесте: ") + rel);
        return p;
    }
    static bool SameSha(string actual, string expected) => !string.IsNullOrEmpty(expected) && string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
    static bool IsUserData(string rel) => rel.StartsWith("userdata/", StringComparison.OrdinalIgnoreCase);

    /// <summary>A running exe cannot be overwritten, but it can be renamed: the old file is removed on the next start.</summary>
    static string? Swap(string dst, string tmp)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
        string? old = null;
        if (File.Exists(dst))
        {
            old = dst + ".old";
            try { File.Delete(old); }
            catch (Exception ex0) { Diag.Warn(ex0); old = dst + "." + Guid.NewGuid().ToString("N")[..6] + ".old"; }   // the old .old is still locked
            File.Move(dst, old);
        }
        File.Move(tmp, dst);
        return old;
    }

    /// <summary>Puts back everything swapped so far: an update is all or nothing.</summary>
    static void Rollback(List<(string dst, string? old)> done)
    {
        foreach (var (d, o) in done)
            try { File.Delete(d); if (o != null) File.Move(o, d); } catch (Exception ex0) { Diag.Warn(ex0); }
    }

    static async Task<string> StageFileAsync(Release rel, ManifestFile f)
    {
        string name = string.IsNullOrEmpty(f.Asset) ? f.Path.Replace('/', '_') : f.Asset;
        if (!rel.Assets.TryGetValue(name, out var url)) throw new Exception(Loc.T("в релизе нет файла ") + name);
        var tmp = Path.Combine(Staging, name + ".new");
        await DownloadAsync(url, tmp);
        if (string.IsNullOrEmpty(f.Sha256)) { File.Delete(tmp); throw new Exception(Loc.T("в манифесте нет SHA-256 для ") + f.Path); }
        if (!SameSha(Sha(tmp), f.Sha256)) { File.Delete(tmp); throw new Exception(Loc.T("файл ") + f.Path + Loc.T(" скачался повреждённым")); }
        return tmp;
    }

    static async Task FetchFileAsync(Release rel, ManifestFile f)
    {
        var tmp = await StageFileAsync(rel, f);
        Swap(Full(f.Path), tmp);
    }

    // ---- update ----
    public static async Task CheckAndApplyAsync(bool silent = false)
    {
        if (Busy) return;
        Busy = true;
        try
        {
            if (OperatingSystem.IsWindows() && !Installed) { if (!silent) Say(Loc.T("Обновление работает только в установленной версии (нет manifest.json).")); return; }
            if (Repo == DefaultRepo) { if (!silent) Say(Loc.T("Не задан репозиторий обновлений: впиши UpdateRepo в settings.json.")); return; }
            Say(Loc.T("Проверяю обновления…"));
            var releases = await ReleasesAsync();
            var rel = releases.Where(r => Allowed(r.Tag)).OrderByDescending(r => r.Tag, Comparer<string>.Create(Compare)).FirstOrDefault();
            if (rel == null) { Say(Loc.T("Релизов пока нет.")); return; }
            if (Compare(rel.Tag, CurrentVersion) <= 0) { Say(Loc.T("У тебя последняя версия (") + CurrentVersion + ")."); return; }
            if (!CanSelfUpdate) { Say(Loc.T("Вышла версия ") + rel.Tag + Loc.T(". Скачай её здесь: ") + (string.IsNullOrEmpty(rel.Url) ? $"https://github.com/{Repo}/releases" : rel.Url)); return; }
            var man = await ManifestOfAsync(rel);
            if (man == null) { Say(Loc.T("В релизе ") + rel.Tag + Loc.T(" нет manifest.json.")); return; }
            Say(Loc.T("Скачиваю ") + rel.Tag + "…");
            if (Settings.D.UpdateMode == "full") await ApplyFullAsync(rel, man); else await ApplyPartialAsync(rel, man);
            File.WriteAllText(ManifestPath, JsonSerializer.Serialize(man, Json));
            PendingRestart = true;
            Say(Loc.T("Обновлено до ") + rel.Tag + Loc.T(". Перезапусти Clawd, чтобы применить."));
        }
        catch (Exception e) { Say(Loc.T("Ошибка обновления: ") + e.Message); }
        finally { Busy = false; try { if (Directory.Exists(Staging)) Directory.Delete(Staging, true); } catch (Exception ex0) { Diag.Warn(ex0); } }
    }

    static async Task ApplyPartialAsync(Release rel, Manifest man)
    {
        // Download and verify every changed file into staging before touching the install folder
        var staged = new List<(string dst, string tmp)>();
        foreach (var f in man.Files.Where(f => !IsUserData(f.Path)))
        {
            var path = Full(f.Path);
            if (File.Exists(path) && SameSha(Sha(path), f.Sha256)) continue;   // unchanged
            Say(Loc.F("Скачиваю {0}…", f.Path));
            staged.Add((path, await StageFileAsync(rel, f)));
        }
        var done = new List<(string dst, string? old)>();
        try { foreach (var (dst, tmp) in staged) done.Add((dst, Swap(dst, tmp))); }
        catch { Rollback(done); throw; }
        RemoveObsolete(man);
        Say(Loc.F("Обновлено файлов: {0}.", staged.Count));
    }

    static async Task ApplyFullAsync(Release rel, Manifest man)
    {
        string zipName = string.IsNullOrEmpty(man.Zip) ? rel.Assets.Keys.FirstOrDefault(k => k.EndsWith(".zip")) ?? "" : man.Zip;
        if (!rel.Assets.TryGetValue(zipName, out var url)) throw new Exception(Loc.T("в релизе нет полного пакета"));
        var zip = Path.Combine(Staging, "full.zip"); var dir = Path.Combine(Staging, "full");
        await DownloadAsync(url, zip);
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        ZipFile.ExtractToDirectory(zip, dir);
        var done = new List<(string dst, string? old)>();
        try
        {
        foreach (var file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
        {
            var rel2 = Path.GetRelativePath(dir, file).Replace('\\', '/');
            if (IsUserData(rel2) || rel2.Equals("manifest.json", StringComparison.OrdinalIgnoreCase)) continue;
            var m = man.Files.FirstOrDefault(x => x.Path == rel2);
            if (m == null) continue;   // not listed in the manifest: not installed
            if (!SameSha(Sha(file), m.Sha256)) throw new Exception(Loc.T("в пакете повреждён файл ") + rel2);
            var dst = Full(rel2);
            done.Add((dst, Swap(dst, file)));
        }
        }
        catch { Rollback(done); throw; }
        RemoveObsolete(man);
    }

    /// <summary>Files of the old version that the new one does not have any more.</summary>
    static void RemoveObsolete(Manifest man)
    {
        var old = LoadLocal();
        if (old == null) return;
        foreach (var f in old.Files)
            if (!IsUserData(f.Path) && man.Files.All(x => x.Path != f.Path))
                try { if (File.Exists(Full(f.Path))) File.Move(Full(f.Path), Full(f.Path) + ".old", true); } catch (Exception ex0) { Diag.Warn(ex0); }
    }

    // ---- repair ----
    static List<ManifestFile> Damaged(Manifest m, bool deep) =>
        m.Files.Where(f => !IsUserData(f.Path)).Where(f =>
        {
            var p = Full(f.Path);
            if (!File.Exists(p)) return true;
            if (new FileInfo(p).Length != f.Size) return true;
            return deep && !SameSha(Sha(p), f.Sha256);
        }).ToList();

    public static async Task RepairAsync(bool deep = true)
    {
        if (Busy) return;
        Busy = true;
        try
        {
            if (!CanSelfUpdate) { Say(Loc.T("Проверка файлов работает только в установленной версии для Windows (нужен manifest.json).")); return; }
            var local = LoadLocal();
            if (local == null) { Say(Loc.T("manifest.json повреждён: переустанови Clawd установщиком.")); return; }
            Say(Loc.T("Проверяю файлы…"));
            var bad = await Task.Run(() => Damaged(local, deep));
            if (bad.Count == 0) { Say(Loc.F("Все файлы целы ({0}).", local.Files.Count)); return; }
            if (Repo == DefaultRepo) { Say(Loc.F("Повреждено файлов: {0}, но не задан репозиторий (UpdateRepo в settings.json).", bad.Count)); return; }
            var all = await ReleasesAsync();
            var rel = all.FirstOrDefault(r => Compare(r.Tag, local.Version) == 0)
                      ?? all.OrderByDescending(r => r.Tag, Comparer<string>.Create(Compare)).FirstOrDefault();
            if (rel == null) { Say(Loc.T("Не нашёл релиз, из которого можно восстановить файлы.")); return; }
            foreach (var f in bad) { Say(Loc.F("Восстанавливаю {0}…", f.Path)); await FetchFileAsync(rel, f); }
            PendingRestart = true;
            Say(Loc.F("Восстановлено файлов: {0}. Перезапусти Clawd.", bad.Count));
        }
        catch (Exception e) { Say(Loc.T("Ошибка восстановления: ") + e.Message); }
        finally { Busy = false; try { if (Directory.Exists(Staging)) Directory.Delete(Staging, true); } catch (Exception ex0) { Diag.Warn(ex0); } }
    }

    public static void Restart()
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (exe != null && !string.Equals(Path.GetFileNameWithoutExtension(exe), "dotnet", StringComparison.OrdinalIgnoreCase))
            {
                var psi = new ProcessStartInfo(exe) { UseShellExecute = false };
                psi.ArgumentList.Add("--restarted");   // the new copy waits until this one has exited (see Program.cs)
                psi.ArgumentList.Add("--wait-pid"); psi.ArgumentList.Add(Environment.ProcessId.ToString());
                Process.Start(psi);
            }
        }
        catch (Exception e) { Diag.Warn(e); }
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d)
            Dispatcher.UIThread.Post(() => d.Shutdown());
        else
            Environment.Exit(0);
    }

    /// <summary>On start: removes leftovers of the last update; after 30 s quietly checks the files and looks for a new version (every 6 hours).</summary>
    public static void Start()
    {
        if (CanSelfUpdate)   // elsewhere the "install folder" can be Downloads or $HOME: never delete files there
        {
            try { foreach (var f in Directory.EnumerateFiles(InstallDir, "*.old", SearchOption.AllDirectories)) try { File.Delete(f); } catch (Exception ex0) { Diag.Warn(ex0); } } catch (Exception ex0) { Diag.Warn(ex0); }
            try { if (Directory.Exists(Staging)) Directory.Delete(Staging, true); } catch (Exception ex0) { Diag.Warn(ex0); }
        }
        var tm = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        tm.Tick += async (_, _) =>
        {
            tm.Interval = TimeSpan.FromHours(6);
            if (!Settings.D.AutoUpdate || (OperatingSystem.IsWindows() && !Installed)) return;
            if (CanSelfUpdate) await RepairAsync(false);
            await CheckAndApplyAsync(true);
        };
        tm.Start();
    }
}
