using System.Globalization;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Styling;

namespace Clawd;

/// <summary>The look of the island: deep matte black like the Dynamic Island, no borders, big soft corners, round glass buttons.</summary>
static class IslandStyle
{
    public static readonly Color Accent = Color.FromRgb(217, 119, 87);
    public static readonly BoxShadows Shadow = BoxShadows.Parse("0 6 22 0 #66000000");

    // 24x24 icons (Material, Apache 2.0)
    public const string IconPlay = "M8 5v14l11-7z";
    public const string IconPause = "M6 19h4V5H6v14zm8-14v14h4V5h-4z";
    public const string IconNext = "M6 18l8.5-6L6 6v12zM16 6v12h2V6h-2z";
    public const string IconPrev = "M6 6h2v12H6zm3.5 6l8.5 6V6z";
    public const string IconRepeat = "M7 7h10v3l4-4-4-4v3H5v6h2V7zm10 10H7v-3l-4 4 4 4v-3h12v-6h-2v4z";
    public const string IconShuffle = "M10.59 9.17L5.41 4 4 5.41l5.17 5.17 1.42-1.41zM14.5 4l2.04 2.04L4 18.59 5.41 20 17.96 7.46 20 9.5V4h-5.5zm.33 9.41l-1.41 1.41 3.13 3.13L14.5 20H20v-5.5l-2.04 2.04-3.13-3.13z";
    public const string IconApps = "M4 8h4V4H4v4zm6 12h4v-4h-4v4zm-6 0h4v-4H4v4zm0-6h4v-4H4v4zm6 0h4v-4h-4v4zm6-10v4h4V4h-4zm-6 4h4V4h-4v4zm6 6h4v-4h-4v4zm0 6h4v-4h-4v4z";
    public const string IconMusic = "M12 3v10.55c-.59-.34-1.27-.55-2-.55-2.21 0-4 1.79-4 4s1.79 4 4 4 4-1.79 4-4V7h4V3h-6z";
    public const string IconGrid = "M3 3h8v8H3V3zm10 0h8v5h-8V3zM3 13h8v8H3v-8zm10-3h8v11h-8V10z";
    public const string IconTimer = "M15 1H9v2h6V1zm-4 13h2V8h-2v6zm8.03-6.61l1.42-1.42c-.43-.51-.9-.99-1.41-1.41l-1.42 1.42C16.07 4.74 14.12 4 12 4c-4.97 0-9 4.03-9 9s4.02 9 9 9 9-4.03 9-9c0-2.12-.74-4.07-1.97-5.61zM12 20c-3.87 0-7-3.13-7-7s3.13-7 7-7 7 3.13 7 7-3.13 7-7 7z";
    public const string IconTune = "M3 17v2h6v-2H3zM3 5v2h10V5H3zm10 16v-2h8v-2h-8v-2h-2v6h2zM7 9v2H3v2h4v2h2V9H7zm14 4v-2H11v2h10zm-6-4h2V7h4V5h-4V3h-2v6z";
    public const string IconClose = "M19 6.41L17.59 5 12 10.59 6.41 5 5 6.41 10.59 12 5 17.59 6.41 19 12 13.41 17.59 19 19 17.59 13.41 12z";

    /// <summary>Matte black with a faint gloss at the top: about rgba(10,10,12,0.9).</summary>
    public static IBrush Surface() => new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Color.FromArgb(232, 24, 24, 28), 0), new GradientStop(Color.FromArgb(232, 9, 9, 11), 1) },
    };

    public static TransformOperations Scale(double v) => TransformOperations.Parse("scale(" + v.ToString(CultureInfo.InvariantCulture) + ")");

    static IBrush White(byte a) => new SolidColorBrush(Color.FromArgb(a, 255, 255, 255));

    /// <summary>Styles for everything inside the island: round soft buttons without borders, soft text boxes.</summary>
    public static Styles Build()
    {
        var st = new Styles();
        st.Add(new Style(x => x.OfType<Button>())
        {
            Setters =
            {
                new Setter(TemplatedControl.ForegroundProperty, Brushes.White),
                new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(0)),
                new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(16)),
                new Setter(TemplatedControl.PaddingProperty, new Thickness(14, 7)),
            },
        });
        st.Add(new Style(x => x.OfType<Button>().Template().OfType<ContentPresenter>().Name("PART_ContentPresenter"))
        {
            Setters =
            {
                new Setter(ContentPresenter.BackgroundProperty, White(26)),
                new Setter(ContentPresenter.CornerRadiusProperty, new CornerRadius(16)),
                new Setter(ContentPresenter.BorderThicknessProperty, new Thickness(0)),
                new Setter(Animatable.TransitionsProperty, new Transitions { new BrushTransition { Property = ContentPresenter.BackgroundProperty, Duration = TimeSpan.FromMilliseconds(180), Easing = new CubicEaseOut() } }),
            },
        });
        st.Add(new Style(x => x.OfType<Button>().Class(":pointerover").Template().OfType<ContentPresenter>().Name("PART_ContentPresenter"))
        { Setters = { new Setter(ContentPresenter.BackgroundProperty, White(48)), new Setter(ContentPresenter.ForegroundProperty, Brushes.White) } });
        st.Add(new Style(x => x.OfType<Button>().Class(":pressed").Template().OfType<ContentPresenter>().Name("PART_ContentPresenter"))
        { Setters = { new Setter(ContentPresenter.BackgroundProperty, White(70)), new Setter(ContentPresenter.ForegroundProperty, Brushes.White) } });
        st.Add(new Style(x => x.OfType<TextBox>())
        {
            Setters =
            {
                new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(14)),
                new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(0)),
                new Setter(TemplatedControl.PaddingProperty, new Thickness(12, 8)),
            },
        });
        return st;
    }
}

/// <summary>A round glass button drawn by hand: a soft circle, a vector icon, smooth hover and press (no Paint-like edges).</summary>
sealed class GlassButton : Control
{
    public static readonly StyledProperty<double> HoverProperty = AvaloniaProperty.Register<GlassButton, double>(nameof(Hover));
    public static readonly StyledProperty<double> PressProperty = AvaloniaProperty.Register<GlassButton, double>(nameof(Press));
    public static readonly StyledProperty<bool> ActiveProperty = AvaloniaProperty.Register<GlassButton, bool>(nameof(Active));
    static GlassButton() { AffectsRender<GlassButton>(HoverProperty, PressProperty, ActiveProperty); }

    public double Hover { get => GetValue(HoverProperty); set => SetValue(HoverProperty, value); }
    public double Press { get => GetValue(PressProperty); set => SetValue(PressProperty, value); }
    public bool Active { get => GetValue(ActiveProperty); set => SetValue(ActiveProperty, value); }
    public event Action? Clicked;

    readonly bool primary;
    readonly string? text;   // for a widget that has no vector icon: its text glyph
    Geometry? icon;
    string? iconData;

    public GlassButton(string? iconData, double diameter, bool primary = false, string? text = null)
    {
        this.iconData = iconData; icon = iconData == null ? null : Geometry.Parse(iconData); this.primary = primary; this.text = text;
        Width = Height = diameter;
        Cursor = new Cursor(StandardCursorType.Hand);
        Transitions = new Transitions
        {
            new DoubleTransition { Property = HoverProperty, Duration = TimeSpan.FromMilliseconds(200), Easing = new CubicEaseOut() },
            new DoubleTransition { Property = PressProperty, Duration = TimeSpan.FromMilliseconds(120), Easing = new CubicEaseOut() },
        };
    }

    public void SetIcon(string data)
    {
        if (data == iconData) return;
        iconData = data; icon = Geometry.Parse(data); InvalidateVisual();
    }

    protected override void OnPointerEntered(PointerEventArgs e) { base.OnPointerEntered(e); Hover = 1; }
    protected override void OnPointerExited(PointerEventArgs e) { base.OnPointerExited(e); Hover = 0; Press = 0; }
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) { Press = 1; e.Handled = true; }
    }
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (Press <= 0) return;
        Press = 0;
        var p = e.GetPosition(this);
        if (p.X >= 0 && p.Y >= 0 && p.X <= Bounds.Width && p.Y <= Bounds.Height) Clicked?.Invoke();
        e.Handled = true;
    }

    public override void Render(DrawingContext ctx)
    {
        double w = Bounds.Width, h = Bounds.Height, d = Math.Min(w, h);
        var c = new Point(w / 2, h / 2);
        ctx.FillRectangle(Brushes.Transparent, new Rect(0, 0, w, h));   // the whole square takes the mouse
        double k = 1 + Hover * 0.07 - Press * 0.12;                     // grows a little on hover, sinks when pressed
        double r = d / 2 * k;
        IBrush bg = primary
            ? new SolidColorBrush(Color.FromArgb((byte)(235 + 20 * Hover), 255, 255, 255))
            : Active ? new SolidColorBrush(Color.FromArgb((byte)(55 + 30 * Hover), IslandStyle.Accent.R, IslandStyle.Accent.G, IslandStyle.Accent.B))
            : new SolidColorBrush(Color.FromArgb((byte)(24 + 30 * Hover + 14 * Press), 255, 255, 255));
        ctx.DrawEllipse(bg, null, c, r, r);
        IBrush ink = primary ? new SolidColorBrush(Color.FromRgb(12, 12, 14))
            : Active ? new SolidColorBrush(IslandStyle.Accent) : new SolidColorBrush(Color.FromArgb(235, 255, 255, 255));
        if (icon == null)
        {
            var ft = new FormattedText(text ?? "", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(FontFamily.Default), d * 0.42 * k, ink);
            ctx.DrawText(ft, new Point(c.X - ft.Width / 2, c.Y - ft.Height / 2));
            return;
        }
        double s = d * (primary ? 0.5 : 0.52) / 24 * k;
        using (ctx.PushTransform(Matrix.CreateScale(s, s) * Matrix.CreateTranslation(c.X - 12 * s, c.Y - 12 * s)))
            ctx.DrawGeometry(ink, null, icon);
    }
}
