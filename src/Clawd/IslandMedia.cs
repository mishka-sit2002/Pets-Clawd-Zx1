using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using System.Globalization;
#if WINRT_MEDIA
using Windows.Media;
using Windows.Media.Control;
using Windows.Storage.Streams;
#endif

namespace Clawd;

/// <summary>What is playing and the player controls: Windows media sessions (Spotify, browsers, ...) or playerctl on Linux.</summary>
static class MediaCtl
{
    /// <summary>Position is the position at the moment At (UTC); while playing, the panel adds the time passed since then.</summary>
    public sealed record Info(string Title, string Artist, bool Playing, bool Repeat, bool Shuffle,
        TimeSpan Position = default, TimeSpan Duration = default, DateTime At = default);
    public static Info? Current { get; private set; }

#if WINRT_MEDIA
    public static bool Supported => OperatingSystem.IsWindows();
    static GlobalSystemMediaTransportControlsSessionManager? mgr;
    static GlobalSystemMediaTransportControlsSession? Session => mgr?.GetCurrentSession();
    static IRandomAccessStreamReference? thumb;

    /// <summary>The cover of the current track, decoded small (256 px). Null if the player gives none.</summary>
    public static async Task<Bitmap?> GetCoverAsync()
    {
        try
        {
            var t = thumb; if (t == null) return null;
            using var st = await t.OpenReadAsync();
            if (st.Size == 0 || st.Size > 4_000_000) return null;
            using var ms = new MemoryStream();
            await st.AsStreamForRead().CopyToAsync(ms);
            ms.Position = 0;
            return Bitmap.DecodeToWidth(ms, 256);
        }
        catch (Exception ex0) { Diag.Warn(ex0); return null; }
    }

    public static async Task Seek(TimeSpan to)
    {
        var s = Session; if (s == null) return;
        var tl = s.GetTimelineProperties();
        await s.TryChangePlaybackPositionAsync((tl.StartTime + to).Ticks);
    }

    public static async Task RefreshAsync()
    {
        try
        {
            mgr ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var s = mgr.GetCurrentSession();
            if (s == null) { Current = null; return; }
            var p = await s.TryGetMediaPropertiesAsync();
            var pb = s.GetPlaybackInfo();
            bool playing = pb.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            var tl = s.GetTimelineProperties();
            var dur = tl.EndTime - tl.StartTime;
            if (dur < TimeSpan.Zero) dur = TimeSpan.Zero;
            var pos = tl.Position - tl.StartTime;
            var age = DateTimeOffset.Now - tl.LastUpdatedTime;   // the player reports the position as of LastUpdatedTime
            if (playing && age > TimeSpan.Zero && age < TimeSpan.FromHours(12)) pos += age;
            if (pos < TimeSpan.Zero) pos = TimeSpan.Zero;
            if (dur > TimeSpan.Zero && pos > dur) pos = dur;
            thumb = p.Thumbnail;
            Current = new Info(p.Title ?? "", p.Artist ?? "", playing,
                pb.AutoRepeatMode == MediaPlaybackAutoRepeatMode.Track || pb.AutoRepeatMode == MediaPlaybackAutoRepeatMode.List,
                pb.IsShuffleActive == true, pos, dur, DateTime.UtcNow);
        }
        catch (Exception ex0) { Diag.Warn(ex0); Current = null; }
    }

    public static async Task PlayPause() { var s = Session; if (s != null) await s.TryTogglePlayPauseAsync(); }
    public static async Task Next() { var s = Session; if (s != null) await s.TrySkipNextAsync(); }
    public static async Task Previous() { var s = Session; if (s != null) await s.TrySkipPreviousAsync(); }
    public static async Task ToggleRepeat() { var s = Session; if (s != null) await s.TryChangeAutoRepeatModeAsync(Current?.Repeat == true ? MediaPlaybackAutoRepeatMode.None : MediaPlaybackAutoRepeatMode.Track); }
    public static async Task ToggleShuffle() { var s = Session; if (s != null) await s.TryChangeShuffleActiveAsync(Current?.Shuffle != true); }
#elif !WINDOWS_AUDIO
    public static bool Supported => OperatingSystem.IsLinux();   // needs playerctl; without it simply "nothing is playing"

    static string? artUrl;
    static readonly HttpClient ArtHttp = new() { Timeout = TimeSpan.FromSeconds(4), MaxResponseContentBufferSize = 4_000_000 };

    public static Task RefreshAsync() => Task.Run(() =>
    {
        // status | title (may contain |) | artist | loop | shuffle | position (us) | length (us) | art url
        var p = Audio.Run("playerctl", "metadata --format \"{{status}}|{{title}}|{{artist}}|{{loop}}|{{shuffle}}|{{position}}|{{mpris:length}}|{{mpris:artUrl}}\"").Trim().Split('|');
        if (p.Length < 8) { Current = null; return; }
        long.TryParse(p[^3], out var posUs); long.TryParse(p[^2], out var lenUs);
        artUrl = p[^1];
        Current = new Info(string.Join("|", p[1..^6]), p[^6], p[0] == "Playing", p[^5] is "Track" or "Playlist", p[^4] == "On",
            TimeSpan.FromMilliseconds(Math.Max(0, posUs) / 1000.0), TimeSpan.FromMilliseconds(Math.Max(0, lenUs) / 1000.0), DateTime.UtcNow);
    });

    /// <summary>The cover from the player: a local file or an https picture of at most 4 MB.</summary>
    public static async Task<Bitmap?> GetCoverAsync()
    {
        try
        {
            var u = artUrl; if (string.IsNullOrEmpty(u)) return null;
            byte[] data;
            if (u.StartsWith("file://", StringComparison.Ordinal))
            {
                var path = Uri.UnescapeDataString(new Uri(u).AbsolutePath);
                var fi = new FileInfo(path);
                if (!fi.Exists || fi.Length > 4_000_000) return null;
                data = await File.ReadAllBytesAsync(path);
            }
            else if (u.StartsWith("https://", StringComparison.Ordinal)) data = await ArtHttp.GetByteArrayAsync(u);
            else return null;
            using var ms = new MemoryStream(data);
            return Bitmap.DecodeToWidth(ms, 256);
        }
        catch (Exception ex0) { Diag.Warn(ex0); return null; }
    }

    public static Task Seek(TimeSpan to) => Ctl("position " + to.TotalSeconds.ToString("F1", CultureInfo.InvariantCulture));

    static Task Ctl(string args) => Task.Run(() => Audio.Run("playerctl", args));
    public static Task PlayPause() => Ctl("play-pause");
    public static Task Next() => Ctl("next");
    public static Task Previous() => Ctl("previous");
    public static Task ToggleRepeat() => Ctl("loop " + (Current?.Repeat == true ? "None" : "Track"));
    public static Task ToggleShuffle() => Ctl("shuffle Toggle");
#else
    public static bool Supported => false;   // Windows 7 build: no media sessions
    public static Task RefreshAsync() => Task.CompletedTask;
    public static Task<Bitmap?> GetCoverAsync() => Task.FromResult<Bitmap?>(null);
    public static Task Seek(TimeSpan to) => Task.CompletedTask;
    public static Task PlayPause() => Task.CompletedTask;
    public static Task Next() => Task.CompletedTask;
    public static Task Previous() => Task.CompletedTask;
    public static Task ToggleRepeat() => Task.CompletedTask;
    public static Task ToggleShuffle() => Task.CompletedTask;
#endif
}

sealed class MediaModule : IslandModule
{
    public override string Id => "media";
    public override string Title => Loc.T("Музыка");
    public override string Glyph => "♪";
    public override string? Icon => IslandStyle.IconMusic;
    public override bool Available => MediaCtl.Supported;
    public override string? Peek => MediaCtl.Current is { Playing: true } m ? Line(m) : null;

    static string Line(MediaCtl.Info m) => string.IsNullOrEmpty(m.Artist) ? m.Title : m.Artist + " — " + m.Title;

    TextBlock? title, artist, tPos, tLen;
    GlassButton? play, rep, shuf;
    Image? coverImg;
    TextBlock? note;
    WaveView? wave;
    BarsView? bars;
    Bitmap? cover;
    string? lastTrack, coverKey;
    int coverTries;
    bool busy, seeded;

    // The panel: cover on the left; on the right a wave, the title, the artist, the progress bars with the time, the buttons.
    public override Control BuildPanel()
    {
        const double C = 96;
        coverImg = new Image { Stretch = Stretch.UniformToFill };
        note = new TextBlock { Text = "♪", FontSize = 30, Opacity = 0.35, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var coverGrid = new Grid();
        coverGrid.Children.Add(note); coverGrid.Children.Add(coverImg);
        var coverBox = new Border
        {
            Width = C, Height = C, CornerRadius = new CornerRadius(20), ClipToBounds = true, VerticalAlignment = VerticalAlignment.Top,
            Background = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)),
            BoxShadow = BoxShadows.Parse("0 6 20 0 #70000000"),
            Child = coverGrid,
        };

        wave = new WaveView { Height = 30 };
        title = new TextBlock { FontSize = 18, FontWeight = FontWeight.Bold, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        artist = new TextBlock { Opacity = 0.75, FontSize = 12, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        bars = new BarsView { Height = 20, Cursor = new Cursor(StandardCursorType.Hand) };
        bars.Seek = async f =>
        {
            var m = MediaCtl.Current;
            if (m == null || m.Duration <= TimeSpan.Zero) return;
            try { await MediaCtl.Seek(m.Duration * Math.Clamp(f, 0, 1)); await RefreshAsync(); } catch (Exception ex0) { Diag.Warn(ex0); }
        };
        tPos = new TextBlock { Text = "00:00", FontSize = 11, Opacity = 0.7 };
        tLen = new TextBlock { Text = "--:--", FontSize = 11, Opacity = 0.7, HorizontalAlignment = HorizontalAlignment.Right };
        var times = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        Grid.SetColumn(tLen, 1);
        times.Children.Add(tPos); times.Children.Add(tLen);

        shuf = Glass(IslandStyle.IconShuffle, 32, MediaCtl.ToggleShuffle); ToolTip.SetTip(shuf, Loc.T("Случайно"));
        var prev = Glass(IslandStyle.IconPrev, 38, MediaCtl.Previous);
        play = Glass(IslandStyle.IconPlay, 48, MediaCtl.PlayPause, primary: true);
        var next = Glass(IslandStyle.IconNext, 38, MediaCtl.Next);
        rep = Glass(IslandStyle.IconRepeat, 32, MediaCtl.ToggleRepeat); ToolTip.SetTip(rep, Loc.T("Повтор"));
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Spacing = 10, Margin = new Thickness(0, 8, 0, 0) };
        foreach (var b in new[] { shuf, prev, play, next, rep }) row.Children.Add(b);

        var right = new StackPanel { Spacing = 5, Margin = new Thickness(22, 0, 0, 0) };
        foreach (var c in new Control[] { wave, title, artist, bars, times, row }) right.Children.Add(c);
        var root = new Grid { ColumnDefinitions = new ColumnDefinitions("96,*") };
        Grid.SetColumn(right, 1);
        root.Children.Add(coverBox); root.Children.Add(right);

        // the animation runs only while the panel is on screen
        var anim = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        anim.Tick += (_, _) => Animate();
        root.AttachedToVisualTree += (_, _) => anim.Start();
        root.DetachedFromVisualTree += (_, _) => anim.Stop();

        Sync();
        return root;
    }

    GlassButton Glass(string icon, double d, Func<Task> act, bool primary = false)
    {
        var b = new GlassButton(icon, d, primary);
        b.Clicked += async () => { try { await act(); await RefreshAsync(); } catch (Exception ex0) { Diag.Warn(ex0); } };
        return b;
    }

    static string Fmt(TimeSpan t) =>
        t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes:00}:{t.Seconds:00}";

    /// <summary>About 25 times a second while the panel is open: the wave and the progress.</summary>
    void Animate()
    {
        var m = MediaCtl.Current;
        bool on = m is { Playing: true };
        // a stylised wave: its height follows the real output level on Windows (a calm one elsewhere); it is not a recording of the sound
        if (wave != null) { wave.Active = on; wave.Step(OperatingSystem.IsWindows() ? Audio.Peak : 0.45); }
        if (bars == null || tPos == null || tLen == null) return;
        if (m != null && m.Duration > TimeSpan.Zero)
        {
            var pos = m.Position + (on ? DateTime.UtcNow - m.At : TimeSpan.Zero);
            if (pos < TimeSpan.Zero) pos = TimeSpan.Zero;
            if (pos > m.Duration) pos = m.Duration;
            bars.Progress = pos / m.Duration;
            tPos.Text = Fmt(pos); tLen.Text = Fmt(m.Duration);
        }
        else { bars.Progress = 0; tPos.Text = "--:--"; tLen.Text = "--:--"; }
    }

    void Sync()
    {
        if (title == null || artist == null || play == null || rep == null || shuf == null) return;
        var m = MediaCtl.Current;
        title.Text = m == null ? Loc.T("Ничего не играет") : m.Title;
        artist.Text = m?.Artist ?? "";
        play.SetIcon(m is { Playing: true } ? IslandStyle.IconPause : IslandStyle.IconPlay);
        rep.Active = m?.Repeat == true; shuf.Active = m?.Shuffle == true;
        if (coverImg != null) { coverImg.Source = cover; if (note != null) note.IsVisible = cover == null; }
    }

    int tickN;
    public override void Tick()
    {
        if (OperatingSystem.IsLinux() && tickN++ % 3 != 0) return;   // on Linux every refresh starts a playerctl process: not every second
        _ = RefreshAsync();
    }

    async Task RefreshAsync()
    {
        if (busy) return;
        busy = true;
        try
        {
            await MediaCtl.RefreshAsync();
            var cur = MediaCtl.Current;
            var k = cur == null ? null : Line(cur);
            if (k != coverKey) { coverKey = k; cover = null; coverTries = 0; bars?.Seed(k ?? ""); }
            // some players deliver the cover a moment after the title: try a few times
            if (k != null && cover == null && coverTries < 3) { coverTries++; cover = await MediaCtl.GetCoverAsync(); }
        }
        finally { busy = false; }
        var m = MediaCtl.Current;
        var key = m == null ? null : Line(m);
        if (seeded && key != null && key != lastTrack && m!.Playing) Say("♪ " + key);   // a new track: the island says so
        lastTrack = key; seeded = true;
        Sync();
    }
}

/// <summary>The glowing line of the reference: a calm line while paused, a lively one while playing.</summary>
sealed class WaveView : Control
{
    const int N = 72;
    readonly double[] ys = new double[N];
    readonly Random rnd = new();
    double amp, phase;
    public bool Active;

    public void Step(double level)
    {
        amp += (Math.Clamp(level, 0, 1) - amp) * 0.2;   // eased: the level is read twice a second
        phase += 0.33;
        double a = Active ? 0.15 + amp * 0.85 : 0.03;
        double v = (Math.Sin(phase) * 0.5 + Math.Sin(phase * 2.7 + 1) * 0.3 + (rnd.NextDouble() - 0.5) * 0.7) * a;
        Array.Copy(ys, 1, ys, 0, N - 1);
        ys[N - 1] = Math.Clamp(v, -1, 1);
        InvalidateVisual();
    }

    public override void Render(DrawingContext ctx)
    {
        double w = Bounds.Width, h = Bounds.Height;
        if (w < 10 || h < 4) return;
        var ink = Color.FromRgb(255, 255, 255);   // the island is always black
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            double step = w / (N - 1), mid = h / 2;
            g.BeginFigure(new Point(2, mid - ys[0] * (mid - 2)), false);
            for (int i = 1; i < N; i++) g.LineTo(new Point(2 + i * step * (w - 2) / w, mid - ys[i] * (mid - 2)));
            g.EndFigure(false);
        }
        ctx.DrawGeometry(null, new Pen(new SolidColorBrush(ink, 0.18), 6, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), geo);   // glow
        ctx.DrawGeometry(null, new Pen(new SolidColorBrush(ink, 0.95), 1.8, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), geo);
        ctx.DrawLine(new Pen(new SolidColorBrush(ink, 0.9), 1.5), new Point(1, h * 0.2), new Point(1, h * 0.8));   // the start marker
    }
}

/// <summary>The progress as small bars (their heights are fixed per track): played ones are bright. A click seeks.</summary>
sealed class BarsView : Control
{
    const int N = 44;
    readonly double[] h = new double[N];
    double progress;
    public double Progress { get => progress; set { if (Math.Abs(value - progress) > 1.0 / N / 2 || value == 0 != (progress == 0)) { progress = value; InvalidateVisual(); } } }
    public Action<double>? Seek;

    public BarsView() { Seed(""); }

    public void Seed(string key)
    {
        int seed = 17;
        foreach (var c in key) seed = unchecked(seed * 31 + c);   // not string.GetHashCode: that one differs on every start
        var r = new Random(seed);
        double prev = 0.5;
        for (int i = 0; i < N; i++) { prev = prev * 0.5 + r.NextDouble() * 0.5; h[i] = 0.2 + prev * 0.8; }
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (Bounds.Width > 0 && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) Seek?.Invoke(e.GetPosition(this).X / Bounds.Width);
    }

    public override void Render(DrawingContext ctx)
    {
        double w = Bounds.Width, hh = Bounds.Height;
        ctx.FillRectangle(Brushes.Transparent, new Rect(0, 0, w, hh));   // so that the whole strip takes clicks
        if (w < 10) return;
        var ink = Color.FromRgb(255, 255, 255);   // the island is always black
        var on = new SolidColorBrush(ink, 0.95);
        var off = new SolidColorBrush(ink, 0.28);
        double slot = w / N, bw = Math.Max(1.5, slot * 0.55);
        int played = (int)Math.Round(Math.Clamp(progress, 0, 1) * N);
        for (int i = 0; i < N; i++)
        {
            double bh = Math.Max(3, h[i] * (hh - 2));
            ctx.FillRectangle(i < played ? on : off, new Rect(i * slot + (slot - bw) / 2, hh - bh, bw, bh), 1);
        }
    }

}
