namespace Clawd;

static class Io
{
    /// <summary>Writes to a temp file and swaps it in: a crash in the middle never leaves a half-written file.</summary>
    public static void WriteAtomic(string path, string text)
    {
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, text);
        File.Move(tmp, path, true);
    }
}
