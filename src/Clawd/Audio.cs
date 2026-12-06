using System.Diagnostics;
#if WINDOWS_AUDIO
using NAudio.CoreAudioApi;
#endif
#if WINRT_MEDIA
using Windows.Media.Control;
#endif

namespace Clawd;

/// <summary>
/// What the PC is playing: whether any media session (Spotify, YouTube Music, browser, ...) is playing,
/// the master volume and the real output level. Windows (NAudio + media sessions), Windows 7 (NAudio only: "playing" = the output is not silent) and Linux (pactl + playerctl, both optional).
/// </summary>
static class Audio
{
    public static bool Playing;
    public static double Volume;   // 0..1 master volume
    public static double Peak;     // 0..1 current output level

    /// <summary>Master volume above which music counts as "loud" at night (0..1). Raise it to make him more tolerant.</summary>
    public const double LoudAt = 0.55;

    static double silentFor;       // seconds the output has been silent (paused tab / muted player still reports "playing")
    public static bool Audible => Playing && silentFor < 3;
    public static bool IsLoud => Audible && Volume >= LoudAt;
    /// <summary>Calm again: nothing audible, clearly below the loud threshold, or turned down by 10+ points since he complained.</summary>
    public static bool IsQuiet(double refVolume) => !Audible || Volume < LoudAt - 0.05 || Volume <= refVolume - 0.10;

#if WINDOWS_AUDIO
    static MMDeviceEnumerator? en;
    static double t;
#if WINRT_MEDIA
    static GlobalSystemMediaTransportControlsSessionManager? mgr;
    static bool requested;

    static async Task InitSessions()
    {
        try { mgr = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync(); } catch (Exception ex0) { Diag.Warn(ex0); }
    }
#endif
#else
    static double lt;
    static int busy;

    static readonly HashSet<string> missingTools = new();
    internal static string Run(string exe, string args)
    {
        lock (missingTools) { if (missingTools.Contains(exe)) return ""; }   // pactl/playerctl not installed: do not try again every 2 seconds
        Process? p0;
        try { p0 = Process.Start(new ProcessStartInfo(exe, args) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true }); }
        catch (System.ComponentModel.Win32Exception) { lock (missingTools) missingTools.Add(exe); return ""; }
        using var p = p0!;
        // read in the background: a hung tool must not block us past the timeout
        var outTask = p.StandardOutput.ReadToEndAsync();
        _ = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(1500)) { try { p.Kill(true); } catch (Exception ex0) { Diag.Warn(ex0); } return ""; }
        return outTask.Wait(500) ? outTask.Result : "";
    }

    static void PollLinux()
    {
        var m = System.Text.RegularExpressions.Regex.Match(Run("pactl", "get-sink-volume @DEFAULT_SINK@"), @"(\d+)%");
        Volume = m.Success ? Math.Min(1.0, int.Parse(m.Groups[1].Value) / 100.0) : 0;
        Playing = Run("playerctl", "status").Contains("Playing");
        silentFor = Playing ? 0 : silentFor + 2;
    }
#endif

    public static void Poll(double dt)
    {
#if WINDOWS_AUDIO
        t -= dt;
        if (t > 0) return;
        t = 0.5;

        try
        {
            en ??= new MMDeviceEnumerator();
            using var dev = en.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            Volume = dev.AudioEndpointVolume.MasterVolumeLevelScalar;
            Peak = dev.AudioMeterInformation.MasterPeakValue;
        }
        catch { Volume = 0; Peak = 0; }
        silentFor = Peak > 0.01 ? 0 : silentFor + 0.5;

#if WINRT_MEDIA
        if (!requested) { requested = true; _ = InitSessions(); }
        bool playing = false;
        try
        {
            if (mgr != null)
                foreach (var s in mgr.GetSessions())
                    if (s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                        playing = true;
        }
        catch (Exception ex0) { Diag.Warn(ex0); }
        Playing = playing;
#else
        Playing = Peak > 0.01;   // Windows 7: no media sessions, so "something is audible" is the best we know
#endif
#else
        if (!OperatingSystem.IsLinux()) return;
        lt -= dt;
        if (lt > 0 || Interlocked.Exchange(ref busy, 1) == 1) return;
        lt = 2;
        _ = Task.Run(() => { try { PollLinux(); } catch { Playing = false; Volume = 0; } finally { busy = 0; } });
#endif
    }
}
