// modcheck: static check of ONE Clawd mod folder (tier "pictures": data only, no code).
// Same limits as src/Clawd/Mods.cs, but STRICT: what the game only logs and skips is an error here.
//   modcheck <mod-folder> [--tier pictures] [--json report.json]
// Exit code: 0 = no errors, 1 = errors found, 2 = bad usage.
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

var a = args.ToList();
string? Opt(string n) { int i = a.IndexOf(n); return i >= 0 && i + 1 < a.Count ? a[i + 1] : null; }
var tier = Opt("--tier") ?? "pictures";
var jsonOut = Opt("--json");
var dir = a.FirstOrDefault(x => !x.StartsWith("--") && x != tier && x != jsonOut);
if (dir == null || !Directory.Exists(dir)) { Console.Error.WriteLine("usage: modcheck <mod-folder> [--tier pictures] [--json report.json]"); return 2; }
if (tier != "pictures") { Console.Error.WriteLine("only tier 'pictures' is checked here; code mods go through tools/modcheck/code-tier + the sandbox"); return 2; }

var issues = new List<(string level, string code, string msg)>();
void Err(string code, string msg) => issues.Add(("error", code, msg));
void Warn(string code, string msg) => issues.Add(("warn", code, msg));
bool IsLink(string p) { try { return (File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0; } catch { return true; } }

const int MaxJson = 64 * 1024, MaxPng = 256 * 1024, MaxText = 32 * 1024, MaxTotal = 1024 * 1024, MaxFiles = 20, MaxMascots = 12;
var allowedExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".json", ".png", ".txt", ".md" };
var nameOk = new Regex(@"^[\w][\w .\-]{0,63}$");
var badText = new Regex(@"(?i)(https?://|ftp://|\\\\|\b[a-z]:\\|\.exe\b|\.dll\b|\.ps1\b|\.bat\b|\.cmd\b|\.vbs\b|\.lnk\b|powershell|cmd\.exe|wscript|mshta)");
byte[] pngEnd = { 0, 0, 0, 0, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82 };

if (IsLink(dir)) Err("LINK", "the mod folder is a link");
if (Directory.GetDirectories(dir).Length > 0) Err("SUBDIR", "subfolders are not allowed in a data mod");

var files = Directory.GetFiles(dir).OrderBy(f => f, StringComparer.Ordinal).ToList();
if (files.Count > MaxFiles) Err("FILES", $"{files.Count} files, at most {MaxFiles}");
long total = 0;
foreach (var f in files)
{
    var n = Path.GetFileName(f); var ext = Path.GetExtension(f); long len = new FileInfo(f).Length; total += len;
    if (IsLink(f)) { Err("LINK", $"{n}: links are not allowed"); continue; }
    if (!nameOk.IsMatch(n)) Err("NAME", $"{n}: odd file name");
    if (!allowedExt.Contains(ext)) { Err("EXT", $"{n}: file type {ext} is not allowed (only .json .png .txt .md)"); continue; }
    var bytes = File.ReadAllBytes(f);
    if (ext.Equals(".png", StringComparison.OrdinalIgnoreCase))
    {
        if (len > MaxPng) Err("SIZE", $"{n}: png is bigger than {MaxPng / 1024} KB");
        byte[] magic = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        if (bytes.Length < 20 || !bytes.Take(8).SequenceEqual(magic)) Err("PNG", $"{n}: not a real PNG");
        else if (!bytes.Skip(bytes.Length - 12).SequenceEqual(pngEnd)) Err("PNG", $"{n}: data after the end of the PNG (hidden payload?)");
    }
    else
    {
        if (len > (ext.Equals(".json", StringComparison.OrdinalIgnoreCase) ? MaxJson : MaxText)) Err("SIZE", $"{n}: file is too big");
        if (bytes.Contains((byte)0)) Err("BINARY", $"{n}: a text file contains binary data");
    }
}
if (total > MaxTotal) Err("TOTAL", $"{total / 1024} KB in total, at most {MaxTotal / 1024} KB");

var modPath = Path.Combine(dir, "mod.json");
if (!File.Exists(modPath)) Err("NOJSON", "mod.json is missing");
else if (new FileInfo(modPath).Length <= MaxJson)
{
    try
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(modPath), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        CheckMod(doc.RootElement);
    }
    catch (Exception e) { Err("JSON", "mod.json cannot be read: " + e.Message); }   // bad JSON or a wrong value type
}

// hash of the whole folder (names + contents): this is what goes into approved.json
using var sha = SHA256.Create();
var sb = new StringBuilder();
foreach (var f in files) sb.Append(Path.GetFileName(f)).Append('\0').Append(Convert.ToHexString(sha.ComputeHash(File.ReadAllBytes(f)))).Append('\n');
var folderHash = Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()))).ToLowerInvariant();

int errors = issues.Count(i => i.level == "error");
foreach (var i in issues) Console.WriteLine($"[{i.level.ToUpper()}] {i.code}: {i.msg}");
Console.WriteLine(errors == 0 ? $"OK ({issues.Count} warnings), sha256 {folderHash}" : $"FAILED: {errors} error(s)");
if (jsonOut != null)
    File.WriteAllText(jsonOut, JsonSerializer.Serialize(new { ok = errors == 0, tier, sha256 = folderHash, files = files.Select(Path.GetFileName), issues = issues.Select(i => new { i.level, i.code, i.msg }) }, new JsonSerializerOptions { WriteIndented = true }));
return errors == 0 ? 0 : 1;

// ---------------------------------------------------------------------------------------------
void CheckMod(JsonElement root)
{
    if (root.ValueKind != JsonValueKind.Object) { Err("JSON", "mod.json must be an object"); return; }
    var known = new HashSet<string> { "format", "id", "name", "version", "author", "description", "category", "mascots", "clawd" };
    foreach (var p in root.EnumerateObject()) if (!known.Contains(p.Name)) Warn("FIELD", $"unknown field \"{p.Name}\" (ignored by Clawd)");
    Walk(root);   // suspicious texts anywhere in the file

    if (!(root.TryGetProperty("format", out var fm) && fm.ValueKind == JsonValueKind.Number && fm.GetInt32() == 1)) Err("FORMAT", "\"format\" must be 1");
    var id = Str(root, "id");
    if (id == null || !Regex.IsMatch(id, @"^[a-z0-9][a-z0-9._-]{2,39}$")) Err("ID", "\"id\" is required: 3-40 chars, a-z 0-9 . _ - (e.g. author.cactus)");
    foreach (var k in new[] { "name", "author" })
    { var v = Str(root, k); if (string.IsNullOrWhiteSpace(v) || v.Length > 40 || v.Any(char.IsControl)) Err("TEXT", $"\"{k}\" is required, up to 40 characters, no control characters"); }
    var ver = Str(root, "version");
    if (ver == null || !Regex.IsMatch(ver, @"^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$")) Err("VERSION", "\"version\" must look like 1.0.0");
    var desc = Str(root, "description");
    if (desc != null && (desc.Length > 300 || desc.Any(c => char.IsControl(c) && c != '\n'))) Err("TEXT", "\"description\" is too long (300) or has control characters");

    bool hasMascots = root.TryGetProperty("mascots", out var ms) && ms.ValueKind == JsonValueKind.Array && ms.GetArrayLength() > 0;
    bool hasSkin = root.TryGetProperty("clawd", out var cl);
    if (!hasMascots && !hasSkin) Err("EMPTY", "the mod has neither \"mascots\" nor \"clawd\"");
    if (hasMascots)
    {
        if (ms.GetArrayLength() > MaxMascots) Err("MASCOTS", $"more than {MaxMascots} mascots");
        var names = new HashSet<string>();
        foreach (var m in ms.EnumerateArray()) CheckMascot(m, names);
    }
    if (hasSkin)
    {
        var body = Str(cl, "body");
        if (body == null || !Regex.IsMatch(body, @"^#?[0-9A-Fa-f]{6}\z")) Err("SKIN", "clawd.body must be a color like #4C6EF5");
        var dk = Str(cl, "dark");
        if (dk != null && !Regex.IsMatch(dk, @"^#?[0-9A-Fa-f]{6}\z")) Err("SKIN", "clawd.dark must be a color like #3B5BDB");
    }
}

void CheckMascot(JsonElement m, HashSet<string> names)
{
    var name = Str(m, "name");
    if (string.IsNullOrWhiteSpace(name) || name.Length > 40 || name.Any(char.IsControl)) { Err("MASCOT", "a mascot needs a \"name\" (up to 40 characters)"); name = "?"; }
    else if (!names.Add(name)) Err("MASCOT", $"\"{name}\": duplicate mascot name");
    if (!m.TryGetProperty("rows", out var r) || r.ValueKind != JsonValueKind.Array) { Err("ROWS", $"\"{name}\": no rows"); return; }
    var rows = new List<string>();
    foreach (var x in r.EnumerateArray()) { if (x.ValueKind != JsonValueKind.String) { Err("ROWS", $"\"{name}\": every row must be a string"); return; } rows.Add(x.GetString()!); }
    if (rows.Count is < 3 or > 16) Err("ROWS", $"\"{name}\": 3 to 16 rows, got {rows.Count}");
    int w = rows.Count == 0 ? 0 : rows.Max(x => x.Length);
    if (w is < 3 or > 16) Err("ROWS", $"\"{name}\": width must be 3 to 16, got {w}");
    if (rows.Any(x => !Regex.IsMatch(x, @"^[A-Za-z0-9.]*\z"))) Err("ROWS", $"\"{name}\": rows may only contain letters, digits and dots");
    var known = new HashSet<char> { '.', 'K', 'W' };
    foreach (var tok in (Str(m, "palette") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries))
    {
        if (!Regex.IsMatch(tok, @"^[A-Za-z0-9]=[0-9A-Fa-f]{6}\z")) Err("PALETTE", $"\"{name}\": bad palette entry \"{tok}\" (use G=3FA34D)");
        else known.Add(tok[0]);
    }
    var unknown = rows.SelectMany(x => x).Where(c => !known.Contains(c)).Distinct().ToArray();
    if (unknown.Length > 0) Err("COLOR", $"\"{name}\": letters without a color: {string.Concat(unknown)}");
    var fx = Str(m, "effect");
    if (fx != null && !Regex.IsMatch(fx, @"^[A-Za-z]{1,20}\z")) Err("EFFECT", $"\"{name}\": odd effect \"{fx}\"");
    if (m.TryGetProperty("month", out var mo) || m.TryGetProperty("day", out var dy))
    {
        m.TryGetProperty("month", out mo); m.TryGetProperty("day", out dy);
        if (mo.ValueKind != JsonValueKind.Number || dy.ValueKind != JsonValueKind.Number) Err("DATE", $"\"{name}\": month and day must be numbers");
        else if (mo.GetInt32() is < 1 or > 12 || dy.GetInt32() < 1 || dy.GetInt32() > DateTime.DaysInMonth(2023, mo.GetInt32())) Err("DATE", $"\"{name}\": impossible date");
    }
}

void Walk(JsonElement e)
{
    switch (e.ValueKind)
    {
        case JsonValueKind.String: var s = e.GetString() ?? ""; if (badText.IsMatch(s)) Err("SUSPICIOUS", $"a text looks like a link, path or program: \"{(s.Length > 40 ? s[..40] : s)}\""); break;
        case JsonValueKind.Object: foreach (var p in e.EnumerateObject()) Walk(p.Value); break;
        case JsonValueKind.Array: foreach (var x in e.EnumerateArray()) Walk(x); break;
    }
}

static string? Str(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
