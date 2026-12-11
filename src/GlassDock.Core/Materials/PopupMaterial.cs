using GlassDock.Core.Settings;

namespace GlassDock.Core.Materials;

public static class PopupMaterial
{
    private static readonly LiquidGlassMaterial FrostedUtilityDefaults =
        GlassVisualProfile.BuiltIn(DockAppearanceMode.Frosted).DockMaterial;

    public static LiquidGlassMaterial FrostedUtilityOptics(LiquidGlassMaterial dockOptics)
    {
        var frosted = FrostedUtilityDefaults;
        return (dockOptics with
        {
            BlurAmount = Math.Max(dockOptics.BlurAmount, frosted.BlurAmount),
            MaterialBlend = frosted.MaterialBlend, SurfaceOpacity = frosted.SurfaceOpacity,
            Saturation = frosted.Saturation, Brightness = frosted.Brightness,
            SpecularIntensity = Math.Min(dockOptics.SpecularIntensity, frosted.SpecularIntensity)
        }).Normalize();
    }

    public const float LiquidBackdropBlur = 2.5f;
    public const float LiquidBackdropExposure = 0f;
    public static LiquidGlassMaterial PopupOptics(LiquidGlassMaterial dockOptics) =>
        (dockOptics with { SpecularIntensity = .26f }).Normalize();
    public static GlassMaterial CreateForPopup(
        DockAppearanceSettings appearance, DockAppearanceMode mode)
    {
        var style = mode.GlassStyle() ?? GlassMaterialMode.Frosted;
        return Create(appearance with { GlassMaterialMode = style });
    }

    public static GlassMaterial Create(DockAppearanceSettings appearance) =>
        appearance.ApplyTo(DockMaterialStylePresets.Create(appearance.GlassMaterialMode), true) with
        {
            CornerRadius = 28,
            BorderThickness = appearance.BorderThickness,
            BorderOpacity = appearance.BorderOpacity,
            EdgeHighlight = 0
        };
}
