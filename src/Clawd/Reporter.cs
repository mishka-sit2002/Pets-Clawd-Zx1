using Avalonia;
using System.Diagnostics;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace Clawd;

/// <summary>
/// Problem reports. Crashes and unhandled errors are written to %LOCALAPPDATA%\Clawd\crashes (without the user name and paths).
/// If the user allowed it in the settings: "ask" opens a ready-made GitHub issue in the browser (nothing is sent without a click),
/// "auto" posts the report to ReportEndpoint (your own tiny relay: a GitHub token must never be shipped inside the app).
/// </summary>
static class Reporter
{
    static readonly HashSet<string> Seen = new();
    static readonly object Gate = new();
    static int count;
    static bool windowOpen;
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

    static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Clawd", "crashes");

    public static void Init()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Record(e.ExceptionObject as Exception, "AppDomain");
        TaskScheduler.UnobservedTaskException += (_, e) => { Record(e.Exception, "Task"); e.SetObserved(); };
        Dispatcher.UIThread.UnhandledException += (_, e) => { Record(e.Exception, "UI"); e.Handled = true; };   // a pet should not die of one bad frame
    }

    /// <summary>Hides the user name and home folder. Whole words only and never for names shorter than 3 characters (a user called "al" must not turn every "al" in the report into &lt;user&gt;).</summary>
    internal static string Scrub(string s)
    {
        // home first: it contains the user name
        foreach (var (what, with) in new[] { (Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "<home>"), (Environment.UserName, "<user>") })
        {
            if (string.IsNullOrEmpty(what) || what.Length < 3) continue;
            s = System.Text.RegularExpressions.Regex.Replace(s, @"(?<![\p{L}\p{N}])" + System.Text.RegularExpressions.Regex.Escape(what) + @"(?![\p{L}\p{N}])", with, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        }
        return s;
    }

    public static string Header(string source) =>
        $"Clawd {Updater.CurrentVersion}\nOS: {RuntimeInformation.OSDescription} ({RuntimeInformation.ProcessArchitecture})\n{Session()}Time (UTC): {DateTime.UtcNow:u}\nSource: {source}\n";

    static string Session() => OperatingSystem.IsLinux()
        ? $"Session: {Environment.GetEnvironmentVariable("XDG_SESSION_TYPE") ?? "?"}, desktop: {Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "?"}\n" : "";

    static void Record(Exception? e, string source)
    {
        if (e == null) return;
        try
        {
            string text = Scrub(Header(source) + "\n" + e);
            string key = (e.GetType().Name + e.Message + (e.StackTrace ?? "").Split('\n').FirstOrDefault()).GetHashCode().ToString();
            int n;
            lock (Gate)
            {
                if (count >= 20 || !Seen.Add(key)) return;   // the same error every frame is written once
                n = ++count;
            }
            Directory.CreateDirectory(Dir);
            File.WriteAllText(Path.Combine(Dir, $"crash-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{n}.txt"), text);
        }
        catch (Exception ex0) { Diag.Warn(ex0); }
    }

    static List<string> Pending()
    {
        try { return Directory.Exists(Dir) ? Directory.GetFiles(Dir, "crash-*.txt").OrderBy(f => f).ToList() : new(); }
        catch { return new(); }
    }

    static void MarkSent(string file)
    {
        try
        {
            var sent = Path.Combine(Dir, "sent"); Directory.CreateDirectory(sent);
            File.Move(file, Path.Combine(sent, Path.GetFileName(file)), true);
        }
        catch (Exception ex0) { Diag.Warn(ex0); }
    }

    /// <summary>After 45 s and then every 5 minutes: if there are unsent reports and the user allowed it, offer to send them.</summary>
    public static void Start()
    {
        var tm = new DispatcherTimer { Interval = TimeSpan.FromSeconds(45) };
        tm.Tick += async (_, _) =>
        {
            tm.Interval = TimeSpan.FromMinutes(5);
            var mode = Settings.D.ReportMode;
            if (mode == "off" || windowOpen) return;
            var files = Pending();
            if (files.Count == 0) return;
            if (mode == "auto" && !string.IsNullOrWhiteSpace(Settings.D.ReportEndpoint))
            {
                foreach (var f in files) if (await PostAsync(File.ReadAllText(f))) MarkSent(f);
                return;
            }
            Ask(files);
        };
        tm.Start();
    }

    static async Task<bool> PostAsync(string report)
    {
        try
        {
            var body = JsonSerializer.Serialize(new { version = Updater.CurrentVersion, report });
            var r = await Http.PostAsync(Settings.D.ReportEndpoint, new StringContent(body, Encoding.UTF8, "application/json"));
            return r.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    static void Ask(List<string> files)
    {
        windowOpen = true;
        string title = "Clawd " + Updater.CurrentVersion + Loc.T(": ошибка");
        var shown = files.Take(3).ToList();   // only these are shown, so only these count as handled
        string body = string.Join("\n\n---\n\n", shown.Select(File.ReadAllText));
        var w = new ReportWindow(title, body, "crash");
        w.Closed += (_, _) => { windowOpen = false; foreach (var f in shown) MarkSent(f); };   // closed with the cross too: do not nag again in 5 minutes
        w.Show();
    }

    /// <summary>"Сообщить о проблеме…": a form the user fills in by hand; version and system are added.</summary>
    public static void Manual()
    {
        string body = Loc.T("Что случилось и что ты ожидал(а):\n\n\n\n---\n") + Header("manual");
        new ReportWindow(Loc.T("Проблема в Clawd ") + Updater.CurrentVersion, body, "bug").Show();
    }
}

class ReportWindow : Window
{
    public bool Handled;   // the user opened it on GitHub or copied it: do not ask again about these crashes

    public ReportWindow(string title, string body, string label)
    {
        Title = Loc.T("Сообщить о проблеме");
        Width = 580; Height = 520; CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var box = new TextBox { Text = body, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 310, FontFamily = new FontFamily("Consolas, monospace"), FontSize = 12 };
        var note = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, Opacity = 0.75, FontSize = 12,
            Text = Loc.T("В отчёте нет личных данных: версия, система и текст ошибки (имя пользователя и пути вырезаны). Прочитай и поправь, если нужно. Ничего не уйдёт, пока ты сам не нажмёшь «Открыть на GitHub»."),
        };
        var open = new Button { Content = Updater.RepoSet ? Loc.T("Открыть на GitHub") : Loc.T("Скопировать (репозиторий не задан)") };
        open.Click += (_, _) =>
        {
            Handled = true;
            string text = box.Text ?? "";
            // the limit is on the ESCAPED length: browsers and ShellExecute cut very long URLs
            if (Uri.EscapeDataString(text).Length > 1500)
            {
                while (text.Length > 0 && Uri.EscapeDataString(text).Length > 1400) text = text[..(int)(text.Length * 0.85)];
                text += Loc.T("\n…(обрезано)");
            }
            if (!Updater.RepoSet) { Copy(box.Text); Close(); return; }   // no repository known: at least copy the text
            string url = $"https://github.com/{Updater.RepoName}/issues/new?labels={label}&title={Uri.EscapeDataString(title)}&body={Uri.EscapeDataString(text)}";
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { Copy(box.Text); }
            Close();
        };
        var copy = new Button { Content = Loc.T("Скопировать") };
        copy.Click += (_, _) => { Handled = true; Copy(box.Text); };
        var no = new Button { Content = Loc.T("Не отправлять") };
        no.Click += (_, _) => { Handled = true; Close(); };
        var never = new Button { Content = Loc.T("Больше не спрашивать") };
        never.Click += (_, _) => { Settings.D.ReportMode = "off"; Settings.Save(); Handled = true; Close(); };

        var row = new WrapPanel();
        foreach (var b in new[] { open, copy, no, never }) { b.Margin = new Thickness(0, 0, 6, 6); row.Children.Add(b); }
        Content = new StackPanel { Margin = new Thickness(16), Spacing = 8, Children = { new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeight.SemiBold }, box, note, row } };
    }

    void Copy(string? text) => _ = TopLevel.GetTopLevel(this)?.Clipboard?.SetTextAsync(text ?? "");
}
