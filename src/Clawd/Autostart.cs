namespace Clawd;

/// <summary>"Start Clawd when I log in" on Linux: an entry in ~/.config/autostart (Windows does it in the installer).</summary>
static class Autostart
{
    static string FilePath => Path.Combine(
        Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } c ? c : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config"),
        "autostart", "clawd.desktop");

    public static bool IsOn => File.Exists(FilePath);

    public static void Set(bool on)
    {
        try
        {
            if (!on) { if (File.Exists(FilePath)) File.Delete(FilePath); return; }
            var exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath,
                "[Desktop Entry]\nType=Application\nName=Clawd\nComment=A little crab living on your taskbar\n" +
                "Exec=\"" + exe.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("%", "%%") + "\"\nIcon=clawd\nTerminal=false\nX-GNOME-Autostart-enabled=true\n");
        }
        catch (Exception ex0) { Diag.Warn(ex0); }
    }
}
