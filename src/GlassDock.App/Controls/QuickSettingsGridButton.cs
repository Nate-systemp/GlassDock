using GlassDock.App.Rendering;
using GlassDock.Core.Materials;
using GlassDock.Core.Settings;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;

namespace GlassDock.App.Controls;

internal sealed class QuickSettingsGridButton : Button, IDisposable
{
    public UtilityGlassSurface Glass { get; } = new();
    private readonly Border fallback = new() { CornerRadius = new(18), IsHitTestVisible = false };
    private readonly SolidColorBrush ink = new();
    private readonly SolidColorBrush rail = new();
    private readonly TranslateTransform upperKnob = new(), lowerKnob = new();
    private readonly bool animations = new global::Windows.UI.ViewManagement.UISettings().AnimationsEnabled;
    private Storyboard? motion;
    private bool openTarget;
    private (DockAppearanceMode Mode, UtilityTheme Theme)? styled;

    internal QuickSettingsGridButton()
    {
        Width = Height = 36;
        MinWidth = MinHeight = 0;
        Padding = new(0);
        BorderThickness = new(0);
        CornerRadius = new(18);
        Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        foreach (var key in new[] { "ButtonBackgroundPointerOver", "ButtonBackgroundPressed", "ButtonBorderBrushPointerOver", "ButtonBorderBrushPressed" })
            Resources[key] = Background;

        var face = new Grid { Width = 36, Height = 36 };
        face.Children.Add(fallback);
        face.Children.Add(Glass.Element);
        var glyph = new Canvas { Width = 22, Height = 20, IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        AddTrack(5, 4, upperKnob);
        AddTrack(15, 17, lowerKnob);
        face.Children.Add(glyph);
        Content = face;
        AutomationProperties.SetName(this, "Open Quick Settings");

        void AddTrack(double y, double x, TranslateTransform motion)
        {
            var track = new Rectangle { Width = 22, Height = 2, RadiusX = 1, RadiusY = 1, Fill = rail };
            Canvas.SetTop(track, y - 1);
            glyph.Children.Add(track);
            var knob = new Ellipse { Width = 7, Height = 7, Fill = ink, RenderTransform = motion };
            Canvas.SetLeft(knob, x - 3.5);
            Canvas.SetTop(knob, y - 3.5);
            glyph.Children.Add(knob);
        }
    }

    internal void Configure(DockAppearanceMode mode, UtilityTheme theme, GlassMaterial material, LiquidGlassMaterial optics, bool highlights)
    {
        if (styled != (mode, theme))
        {
            styled = (mode, theme);
            var iconTheme = mode.GlassStyle() is null ? mode == DockAppearanceMode.Light ? UtilityTheme.Light : UtilityTheme.Dark : theme;
            var color = UtilityColors.Icon(iconTheme, false);
            ink.Color = global::Windows.UI.Color.FromArgb(255, (byte)(color >> 16), (byte)(color >> 8), (byte)color);
            rail.Color = global::Windows.UI.Color.FromArgb(130, ink.Color.R, ink.Color.G, ink.Color.B);
            Glass.UseDockMaterial = mode is DockAppearanceMode.Frosted;
            fallback.Background = new SolidColorBrush(mode.GlassStyle() is null
                ? Desktop.DockControlPalette.SolidSurface(mode) : Glass.UseDockMaterial
                    ? Microsoft.UI.Colors.Transparent : Desktop.DockControlPalette.Surface(mode, 24));
        }
        Glass.Configure(mode, material, optics, highlights, 1);
    }

    internal void SetOpen(bool open)
    {
        if (openTarget == open) return;
        openTarget = open;
        var upperStart = upperKnob.X;
        var lowerStart = lowerKnob.X;
        motion?.Stop();
        motion = null;
        upperKnob.X = open ? 9 : 0;
        lowerKnob.X = open ? -9 : 0;
        AutomationProperties.SetName(this, open ? "Close Quick Settings" : "Open Quick Settings");
        if (!animations) return;

        var next = new Storyboard();
        motion = next;
        Animate(upperKnob, upperStart);
        Animate(lowerKnob, lowerStart);
        next.Completed += (_, _) => { if (ReferenceEquals(motion, next)) { next.Stop(); motion = null; } };
        next.Begin();

        void Animate(TranslateTransform knob, double from)
        {
            var animation = new DoubleAnimation { From = from, To = knob.X,
                Duration = TimeSpan.FromMilliseconds(180), EnableDependentAnimation = true,
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } };
            Storyboard.SetTarget(animation, knob);
            Storyboard.SetTargetProperty(animation, "X");
            next.Children.Add(animation);
        }
    }

    public void Dispose() { motion?.Stop(); motion = null; Glass.Dispose(); }
}
