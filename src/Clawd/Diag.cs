using System.Runtime.CompilerServices;

namespace Clawd;

/// <summary>Quiet problems (things that must not crash a pet but should not vanish either): crashes/quiet.log, deduplicated and size-limited.</summary>
static class Diag
{
    static readonly HashSet<string> seen = new();
    static readonly object gate = new();
    static int count;

    public static void Warn(Exception e, [CallerMemberName] string where = "", [CallerFilePath] string file = "")
    {
        try
        {
            lock (gate)
            {
                if (count >= 100) return;
                var src = Path.GetFileNameWithoutExtension(file);
                if (!seen.Add(src + ":" + where + ":" + e.GetType().Name + e.Message)) return;
                count++;
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Clawd", "crashes");
                Directory.CreateDirectory(dir);
                var path = Path.Combine(dir, "quiet.log");
                if (File.Exists(path) && new FileInfo(path).Length > 256 * 1024) return;
                File.AppendAllText(path, Reporter.Scrub($"{DateTime.UtcNow:u} {src}.{where}: {e.GetType().Name}: {e.Message}") + "\n");
            }
        }
        catch { }
    }
}
