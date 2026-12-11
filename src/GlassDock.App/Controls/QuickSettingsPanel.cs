using System.Numerics;
using GlassDock.App.Desktop;
using GlassDock.App.Rendering;
using GlassDock.Core.Materials;
using GlassDock.Core.Settings;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;

namespace GlassDock.App.Controls;

internal sealed class QuickSettingsPanel : Canvas, IUtilityPanel
{
    internal static readonly UtilityKind[] CircleOrder = [UtilityKind.Wifi, UtilityKind.Bluetooth, UtilityKind.AirplaneMode,
        UtilityKind.Focus, UtilityKind.NightLight, UtilityKind.BatterySaver];
    private readonly List<(UtilityButton Button, Border Host)> circles = [];
    private readonly List<VerticalUtilityCapsule> capsules = [];
    private readonly VerticalUtilityCapsule? brightnessCapsule;
    private readonly List<UtilityGlassSurface> surfaces = [];
    private readonly Canvas capsuleCanvas = new();
    private readonly Border capsuleHost;
    private readonly Motion presentation = new(), capsuleMotion = new();
    private readonly DockAppearanceMode mode;
    private readonly UtilityTheme theme;
    private readonly double diameter, iconSize;
    private readonly float scale;
    private GlassMaterial material = new();
    private LiquidGlassMaterial optics = new();
    private bool highlights, disposed;
    private double availableHeight = 1000, gridLeft, gridTop, gridWidth, gridHeight;
    private int capsuleRevision;
    private Vector2 origin;
    public FrameworkElement View => this;
    public IReadOnlyList<UtilityGlassSurface> GlassSurfaces => surfaces;
    public int GlassTargetsRevision => 0;
    public event EventHandler? GlassChanged;
    internal event EventHandler? DismissRequested;
    internal event EventHandler? BrightnessMonitorRequested;
    internal FrameworkElement? BrightnessAnchor => brightnessCapsule?.View;
    internal Vector4 ColumnBounds => new(origin.X + (float)gridLeft, origin.Y + (float)gridTop, (float)gridWidth, (float)gridHeight);
    internal IEnumerable<UtilityGlassSurface> CapsuleSurfaces => capsules.Select(c => c.Glass);
    internal bool UseNativeBackdrop { get; set; }

    internal IEnumerable<(Vector4 Bounds, float Opacity)> NativeGlassSurfaces(FrameworkElement relativeTo)
    {
        foreach (var (button, host) in circles)
        {
            if (!button.IsLoaded || button.Visibility != Visibility.Visible || host.Visibility != Visibility.Visible ||
                !(button.Glass.UsesNativeDockBackdrop || button.NeedsNativeToggleUnderlay)) continue;
            yield return Surface(button, host.Opacity * button.Opacity);
        }
        if (capsuleHost.Visibility != Visibility.Visible) yield break;
        foreach (var capsule in capsules)
        {
            if (!capsule.View.IsLoaded || capsule.View.Visibility != Visibility.Visible || !capsule.Glass.UsesNativeDockBackdrop) continue;
            yield return Surface(capsule.View, capsuleHost.Opacity * capsule.View.Opacity);
        }

        (Vector4 Bounds, float Opacity) Surface(FrameworkElement element, double opacity)
        {
            var rect = element.TransformToVisual(relativeTo).TransformBounds(new(0, 0, element.Width, element.Height));
            return (new((float)rect.X, (float)rect.Y, (float)rect.Width, (float)rect.Height), (float)opacity);
        }
    }

    internal QuickSettingsPanel(IReadOnlyDictionary<UtilityKind, UtilityButton> buttons, UtilityKind[] selected,
        DockAppearanceMode mode, UtilityTheme theme, double diameter, double iconSize, float scale,
        Func<UtilityHudValue> volume, Action<float> setVolume, Func<UtilityHudValue> brightness, Action<float> setBrightness)
    {
        this.mode = mode; this.theme = theme; this.diameter = diameter * .85; this.iconSize = iconSize * .85; this.scale = scale;
        Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        PointerPressed += (_, e) =>
        {
            if (ReferenceEquals(e.OriginalSource, this) || ReferenceEquals(e.OriginalSource, capsuleCanvas))
                DismissRequested?.Invoke(this, EventArgs.Empty);
        };
        capsuleHost = Wrap(capsuleCanvas); Children.Add(capsuleHost);
        if (selected.Contains(UtilityKind.Volume)) capsules.Add(new("Master volume", volume, setVolume));
        if (selected.Contains(UtilityKind.Brightness))
        {
            brightnessCapsule = new("Display brightness", brightness, setBrightness); capsules.Add(brightnessCapsule);
            brightnessCapsule.View.ContextRequested += (_, e) => { e.Handled = true; BrightnessMonitorRequested?.Invoke(this, EventArgs.Empty); };
        }
        foreach (var capsule in capsules) { capsuleCanvas.Children.Add(capsule.View); surfaces.Add(capsule.Glass); }
        foreach (var kind in CircleOrder.Where(selected.Contains))
        {
            if (!buttons.TryGetValue(kind, out var button)) continue;
            button.SetFloatingPresentation(true);
            var host = Wrap(button); circles.Add((button, host)); Children.Add(host); surfaces.Add(button.Glass);
            button.GeometryChanged += ChildGeometryChanged;
        }
        LayoutControls();
    }

    private static Border Wrap(UIElement child) => new()
    {
        Child = child, Opacity = 0, RenderTransformOrigin = new(.5, .5),
        RenderTransform = new CompositeTransform { ScaleX = .86, ScaleY = .86, TranslateY = 10 }
    };
    private void ChildGeometryChanged(object? sender, EventArgs args) => GlassChanged?.Invoke(this, EventArgs.Empty);
    private void AnimationFrame(object? sender, object args) => GlassChanged?.Invoke(this, EventArgs.Empty);

    private void LayoutControls()
    {
        var gap = 8d * scale;
        var columns = Math.Min(2, circles.Count);
        var rows = columns == 0 ? 0 : (circles.Count + columns - 1) / columns;
        var rowGap = rows <= 1 ? 0 : Math.Min(gap, availableHeight / (2 * rows));
        var cellSize = rows == 0 ? 0 : Math.Min(diameter, (availableHeight - rowGap * (rows - 1)) / rows);
        gridWidth = columns * cellSize + Math.Max(0, columns - 1) * gap;
        gridHeight = rows * cellSize + Math.Max(0, rows - 1) * rowGap;
        var minimumBodyHeight = capsules.Count == 0 && rows > 0 ? gridHeight : 120 * scale;
        var bodyHeight = Math.Min(availableHeight, Math.Max(minimumBodyHeight, gridHeight));
        Height = bodyHeight;
        var capsuleWidth = 36d;
        capsuleCanvas.Width = capsuleHost.Width = capsules.Count * capsuleWidth + Math.Max(0, capsules.Count - 1) * gap;
        capsuleCanvas.Height = capsuleHost.Height = bodyHeight;
        var bodyWidth = capsuleHost.Width + gridWidth + (capsules.Count > 0 && columns > 0 ? gap : 0);
        Width = Math.Max(36, bodyWidth);
        var bodyLeft = (Width - bodyWidth) / 2;
        Canvas.SetLeft(capsuleHost, bodyLeft);
        gridLeft = Width - bodyLeft - gridWidth;
        gridTop = (bodyHeight - gridHeight) / 2;
        for (var i = 0; i < capsules.Count; ++i)
        {
            capsules[i].Configure(capsuleWidth, bodyHeight, mode, theme, material, optics, scale, highlights);
            Canvas.SetLeft(capsules[i].View, i * (capsuleWidth + gap));
        }
        for (var i = 0; i < circles.Count; ++i)
        {
            var (button, host) = circles[i];
            host.Width = host.Height = cellSize;
            button.Configure(cellSize, Math.Min(iconSize, cellSize * .54), theme, mode, cellSize);
            button.Glass.Configure(mode, material, optics, highlights, scale);
            var row = i / columns;
            var column = i % columns;
            var rowCount = Math.Min(columns, circles.Count - row * columns);
            var rowInset = (columns - rowCount) * (cellSize + gap) / 2;
            Canvas.SetLeft(host, gridLeft + rowInset + column * (cellSize + gap));
            Canvas.SetTop(host, gridTop + row * (cellSize + rowGap));
        }
        capsuleHost.Visibility = capsules.Count == 0 ? Visibility.Collapsed : capsuleHost.Visibility;
    }

    public void SetAvailableHeight(double height)
    {
        height = Math.Max(1, height);
        if (Math.Abs(availableHeight - height) < .5) return;
        availableHeight = height; LayoutControls();
    }
    public void ConfigureGlass(GlassMaterial material, LiquidGlassMaterial optics, float scale, bool highlights)
    {
        this.material = material; this.optics = optics; this.highlights = highlights; LayoutControls();
    }
    public Task RefreshAsync() { RefreshValues(); return Task.CompletedTask; }
    internal void RefreshValues() { foreach (var capsule in capsules) capsule.Update(); }

    public bool PositionGlass(FrameworkElement relativeTo, Vector2 origin, bool active)
    {
        this.origin = origin + new Vector2((float)UtilityPopupWindow.Gutter);
        var changed = false;
        foreach (var (button, _) in circles) changed |= Position(button, button.Glass);
        foreach (var capsule in capsules) changed |= Position(capsule.View, capsule.Glass);
        return changed;

        bool Position(FrameworkElement element, UtilityGlassSurface glass)
        {
            var rect = element.TransformToVisual(relativeTo).TransformBounds(new(0, 0, element.Width, element.Height));
            var next = new Vector4(origin.X + (float)rect.X, origin.Y + (float)rect.Y, (float)element.Width, (float)element.Height);
            var visible = active && mode.GlassStyle() is not null && element.IsLoaded && element.Visibility == Visibility.Visible &&
                (element.Parent is not FrameworkElement parent || parent.Visibility == Visibility.Visible);
            var native = UseNativeBackdrop && glass.UsesNativeDockBackdrop;
            changed |= glass.Bounds != next || glass.Active != (visible && !native);
            glass.Bounds = next; glass.Active = visible && !native;
            if (native) glass.Hide();
            return changed;
        }
    }

    internal async Task AnimateAsync(bool hide)
    {
        capsuleRevision++; capsuleMotion.Stop();
        var controls = circles.Select(c => c.Host).ToList();
        if (capsules.Count > 0 && capsuleHost.Visibility == Visibility.Visible) controls.Insert(0, capsuleHost);
        CompositionTarget.Rendering -= AnimationFrame; CompositionTarget.Rendering += AnimationFrame;
        try { await presentation.Play(controls, hide, stagger: true); }
        finally { if (!presentation.Running && !capsuleMotion.Running) CompositionTarget.Rendering -= AnimationFrame; }
    }

    internal async Task ShowCapsulesAsync(bool show)
    {
        var current = ++capsuleRevision;
        if (capsules.Count == 0) return;
        capsuleHost.Visibility = Visibility.Visible;
        CompositionTarget.Rendering -= AnimationFrame; CompositionTarget.Rendering += AnimationFrame;
        await capsuleMotion.Play(new[] { capsuleHost }, !show, stagger: false);
        if (!disposed && current == capsuleRevision && !show) capsuleHost.Visibility = Visibility.Collapsed;
        GlassChanged?.Invoke(this, EventArgs.Empty);
        if (!presentation.Running && !capsuleMotion.Running) CompositionTarget.Rendering -= AnimationFrame;
    }

    internal void ReleaseButtons()
    {
        foreach (var (button, host) in circles)
        {
            button.GeometryChanged -= ChildGeometryChanged;
            host.Child = null; button.SetFloatingPresentation(false); button.HighlightSource(false);
        }
        circles.Clear();
    }
    public void Dispose()
    {
        if (disposed) return;
        disposed = true; capsuleRevision++; presentation.Stop(); capsuleMotion.Stop(); CompositionTarget.Rendering -= AnimationFrame;
        ReleaseButtons();
        foreach (var capsule in capsules) capsule.Dispose();

        // Utility buttons are returned to the dock by ReleaseButtons; only
        // temporary capsule hosts belong to this one-shot popup panel.
        capsuleCanvas.Children.Clear();
        Children.Clear();
        capsules.Clear();
        surfaces.Clear();
        GlassChanged = null;
        DismissRequested = null;
        BrightnessMonitorRequested = null;
    }

    private sealed class Motion
    {
        private Storyboard? story;
        private TaskCompletionSource? completion;
        private IReadOnlyList<Border> activeControls = Array.Empty<Border>();
        internal bool Running => completion is { Task.IsCompleted: false };
        internal void Stop()
        {
            var values = activeControls.Select(c => (Control: c, c.Opacity, Transform: (CompositeTransform)c.RenderTransform,
                X: ((CompositeTransform)c.RenderTransform).ScaleX, Y: ((CompositeTransform)c.RenderTransform).TranslateY)).ToArray();
            story?.Stop(); story = null;
            foreach (var value in values)
            {
                value.Control.Opacity = value.Opacity;
                value.Transform.ScaleX = value.Transform.ScaleY = value.X; value.Transform.TranslateY = value.Y;
            }
            activeControls = Array.Empty<Border>(); completion?.TrySetResult(); completion = null;
        }
        internal Task Play(IReadOnlyList<Border> controls, bool hide, bool stagger)
        {
            var sampled = controls.Select(c => (c.Opacity, Transform: (CompositeTransform)c.RenderTransform,
                X: ((CompositeTransform)c.RenderTransform).ScaleX, Y: ((CompositeTransform)c.RenderTransform).TranslateY)).ToArray();
            Stop();
            activeControls = controls;
            var reduced = !new global::Windows.UI.ViewManagement.UISettings().AnimationsEnabled;
            var next = new Storyboard(); story = next;
            var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously); completion = done;
            for (var i = 0; i < controls.Count; ++i)
            {
                var element = controls[i]; var from = sampled[i];
                var delay = reduced || !stagger ? 0 : (hide ? controls.Count - 1 - i : i) * (hide ? 25 : 40);
                element.Opacity = hide ? 0 : 1;
                Add(element, "Opacity", from.Opacity, element.Opacity, opacity: true);
                from.Transform.ScaleX = from.Transform.ScaleY = reduced || !hide ? 1 : .86;
                from.Transform.TranslateY = reduced || !hide ? 0 : 10;
                if (!reduced)
                {
                    Add(from.Transform, "ScaleX", from.X, from.Transform.ScaleX);
                    Add(from.Transform, "ScaleY", from.X, from.Transform.ScaleY);
                    Add(from.Transform, "TranslateY", from.Y, from.Transform.TranslateY);
                }
                void Add(DependencyObject target, string property, double start, double end, bool opacity = false)
                {
                    var duration = reduced ? 100 : hide ? 140 : 260;
                    var animation = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(delay + duration), EnableDependentAnimation = true };
                    animation.KeyFrames.Add(new DiscreteDoubleKeyFrame { KeyTime = KeyTime.FromTimeSpan(TimeSpan.Zero), Value = start });
                    if (delay > 0) animation.KeyFrames.Add(new DiscreteDoubleKeyFrame { KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay)), Value = start });
                    animation.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay + duration)), Value = end,
                        EasingFunction = !hide && !opacity ? new BackEase { Amplitude = .3, EasingMode = EasingMode.EaseOut }
                            : new CubicEase { EasingMode = hide ? EasingMode.EaseIn : EasingMode.EaseOut } });
                    Storyboard.SetTarget(animation, target); Storyboard.SetTargetProperty(animation, property); next.Children.Add(animation);
                }
            }
            if (next.Children.Count == 0) { done.TrySetResult(); return done.Task; }
            next.Completed += (_, _) => { if (ReferenceEquals(story, next)) { next.Stop(); story = null; activeControls = Array.Empty<Border>(); } done.TrySetResult(); };
            next.Begin(); return done.Task;
        }
    }
}
