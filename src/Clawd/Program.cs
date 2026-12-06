using Avalonia;

namespace Clawd;

class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // after an update/restart the old copy may still be closing: wait for it up to 10 s instead of silently quitting
        bool restarted = Array.IndexOf(args, "--restarted") >= 0;
        int wi = Array.IndexOf(args, "--wait-pid");
        if (wi >= 0 && wi + 1 < args.Length && int.TryParse(args[wi + 1], out var oldPid))
        {
            try { using var old = System.Diagnostics.Process.GetProcessById(oldPid); old.WaitForExit(15000); }
            catch (ArgumentException) { }   // the old copy is already gone
            catch (InvalidOperationException) { }
        }
        Mutex? mutex = null;
        bool isNew = false;
        for (int i = 0; i < (restarted ? 20 : 1); i++)
        {
            mutex?.Dispose();
            mutex = new Mutex(true, "Clawd.SingleInstance", out isNew);
            if (isNew) break;
            Thread.Sleep(500);
        }
        if (!isNew) { mutex?.Dispose(); return; }   // already running
        using (mutex) BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}
