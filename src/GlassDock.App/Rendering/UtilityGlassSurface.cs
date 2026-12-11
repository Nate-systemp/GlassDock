using System.Numerics;
using GlassDock.Core.Materials;
using GlassDock.Core.Settings;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.UI.Xaml;

namespace GlassDock.App.Rendering;

internal sealed class UtilityGlassSurface : IDisposable
{
    private readonly LiquidGlassDrawingTarget target = new();
    private readonly LiquidGlassRim rim = new();
    private readonly Action<CanvasDrawingSession, CanvasGeometry> drawRim;
    private LiquidGlassMaterial material = new();
    private GlassMaterial backdrop = new();
    private GlassMaterial? appliedBackdrop;
    private GlassMaterial? resolvedBackdropSource, resolvedBackdrop;
    private float? resolvedBackdropScale;
    private DockAppearanceMode mode;
    private ArithmeticCompositeEffect? materialEffect;
    private GaussianBlurEffect? baseBlur, materialBlur;
    private GaussianBlurEffect? blur;
    private bool highlights;
    private PixelShaderEffect? shader;
    private LiquidGlassShaderState? previous;
    private CanvasGeometry? geometry;
    private CanvasDevice? renderingDevice;
    private float diameter, dpi, layoutScale;
    private float height, radius;
    public bool Circular { get; init; } = true;
    public float CornerRadius { get; set; } = 24;
    public bool HasFrame { get; private set; }
    public event EventHandler? RenderingChanged;
    public FrameworkElement Element => target.Element;
    public Vector4 Bounds { get; set; }
    public bool Active { get; set; }
    public bool UseDockMaterial { get; set; }
    public bool UsesNativeDockBackdrop => UseDockMaterial && mode is DockAppearanceMode.Frosted;
    public UtilityGlassSurface() => drawRim = (drawing, shape) =>
    {
        if (UseDockMaterial && mode is DockAppearanceMode.Frosted) return;
        rim.Draw(drawing, shape, new(0, 0, diameter / dpi, height / dpi), dpi,
            material, dockSurface: true, strokeScale: layoutScale, highlights: highlights);
    };

    public void Configure(DockAppearanceMode mode, GlassMaterial backdrop, LiquidGlassMaterial optics, bool highlights, float layoutScale)
    {
        if (this.mode != mode) ReleaseEffects();
        this.mode = mode; this.backdrop = backdrop; material = optics;
        this.highlights = highlights; this.layoutScale = layoutScale;
    }

    public void Draw(CanvasDevice device, CanvasBitmap bitmap, Vector2 origin, Vector2 frame, float scale)
    {
        if (!Active) return;
        if (renderingDevice is not null && !ReferenceEquals(renderingDevice, device)) Dispose();
        renderingDevice = device;
        var size = Bounds.Z * scale;
        var nextHeight = Bounds.W * scale;
        var nextRadius = Circular ? size / 2 : Math.Min(CornerRadius * scale, Math.Min(size, nextHeight) / 2);
        if (geometry is null || size != diameter || nextHeight != height || radius != nextRadius)
        {
            geometry?.Dispose(); diameter = size; height = nextHeight; radius = nextRadius;
            geometry = Circular ? CanvasGeometry.CreateEllipse(device, size / 2, size / 2, size / 2, size / 2)
                : CanvasGeometry.CreateRoundedRectangle(device, 0, 0, size, height, radius, radius);
        }
        dpi = scale;
        var bounds = Bounds * scale + new Vector4(origin, 0, 0);
        try
        {
            if (mode == DockAppearanceMode.Clear)
            {
                shader ??= new PixelShaderEffect(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Rendering", "Shaders", "LiquidGlass.bin")));
                blur ??= new() { BorderMode = EffectBorderMode.Hard };
                blur.Source = bitmap; blur.BlurAmount = material.BlurAmount * scale;
                blur.Optimization = GlassEffectGraph.Quality((int)material.BlurQuality);
                shader.Source1 = blur.BlurAmount > 0 ? blur : bitmap;
                LiquidGlassShader.Configure(shader, material, scale, bounds,
                    new(bounds.X + size / 2, size / 2, 0, radius), frame, Vector4.Zero, ref previous);
                target.Draw(device, shader, geometry, new(bounds.X, bounds.Y, size, height), scale, drawRim);
            }
            else
            {
                // Native dock material does not depend on rasterization scale.
                float? physicalScale = UseDockMaterial ? null : scale;
                if (resolvedBackdrop is null || resolvedBackdropSource != backdrop || resolvedBackdropScale != physicalScale)
                {
                    resolvedBackdrop = physicalScale is { } factor ? backdrop with { BlurAmount = backdrop.BlurAmount * factor }
                        : RefractionLayer.ForNativeBackend(backdrop);
                    resolvedBackdropSource = backdrop;
                    resolvedBackdropScale = physicalScale;
                }
                var physical = resolvedBackdrop;
                if (materialEffect is null || physical != appliedBackdrop)
                {
                    materialEffect?.Dispose();
                    materialEffect = (ArithmeticCompositeEffect)GlassEffectGraph.Create(bitmap, bitmap,
                        physical.BlurQuality, physical, DockMaterialRendering.BaseBlur(mode.GlassStyle(), physical.BlurAmount));
                    baseBlur = (GaussianBlurEffect)materialEffect.Source1;
                    var composite = (CompositeEffect)materialEffect.Source2;
                    materialBlur = (GaussianBlurEffect)((SaturationEffect)((ExposureEffect)((ContrastEffect)composite.Sources[0]).Source).Source).Source;
                    appliedBackdrop = physical;
                }
                baseBlur!.Source = bitmap; materialBlur!.Source = bitmap;
                target.Draw(device, materialEffect, geometry, new(bounds.X, bounds.Y, size, height), scale, drawRim);
            }
            Element.Opacity = UseDockMaterial && mode is DockAppearanceMode.Frosted
                ? material.SurfaceOpacity : 1;
            Element.Visibility = Visibility.Visible;
            if (!HasFrame) { HasFrame = true; RenderingChanged?.Invoke(this, EventArgs.Empty); }
        }
        finally
        {
            if (shader is not null) shader.Source1 = null;
            if (blur is not null) blur.Source = null;
            if (baseBlur is not null) baseBlur.Source = null;
            if (materialBlur is not null) materialBlur.Source = null;
        }
    }

    public void Hide()
    {
        Element.Visibility = Visibility.Collapsed;
        if (HasFrame) { HasFrame = false; RenderingChanged?.Invoke(this, EventArgs.Empty); }
    }

    private void ReleaseEffects()
    {
        shader?.Dispose(); shader = null; previous = null;
        blur?.Dispose(); blur = null;
        materialEffect?.Dispose(); materialEffect = null; appliedBackdrop = null;
        resolvedBackdropSource = resolvedBackdrop = null;
        baseBlur = materialBlur = null;
    }

    public void Dispose()
    {
        renderingDevice = null;
        ReleaseEffects();
        Element.Visibility = Visibility.Collapsed;
        if (HasFrame) { HasFrame = false; RenderingChanged?.Invoke(this, EventArgs.Empty); }
        geometry?.Dispose(); geometry = null; target.Dispose(); rim.Dispose();
    }
}
