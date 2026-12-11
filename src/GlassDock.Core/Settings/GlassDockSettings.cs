namespace GlassDock.Core.Settings;

public enum DockDisplayMode
{
    Primary = 0,
    Pointer = 1,
    Foreground = 2,
    AllDisplays = 3
}

public enum AppIconStyle { Original, Custom }
public sealed record CustomAppIcon(Guid Asset, string Creator, bool UseOriginal = false, bool Imported = false);

public sealed record GlassDockSettings
{
    public const int CurrentSchemaVersion = 1;
    public const double DefaultBottomMargin = 24;
    public const int DefaultAutoHideDelayMilliseconds = 1000;
    public const int DefaultPeekDelayMilliseconds = 2000;
    public const double DefaultIconSize = 28;
    public const double DefaultMagnificationScale = 1.24;
    public const double DefaultIconSpacing = 6;
    public const double DefaultGlassBlurAmount = 20;
    public const double DefaultDockOpacity = 0.78;
    public const double DefaultBorderThickness = 1.05;
    public const double DefaultBorderOpacity = 0.78;
    public const bool DefaultHoverWaveEnabled = true;
    public const bool DefaultHoverToExpandOnly = false;
    public const bool DefaultPinDock = false;
    public const double DefaultClearRefractionStrength = 12;
    public const double DefaultSpecularHighlightAngle = 45;
    public const bool DefaultCircularHighlightsEnabled = true;
    public const bool DefaultLaunchAtStartup = false;
    public const bool DefaultNotificationBadgesEnabled = false;
    public const GlassMaterialMode DefaultGlassMaterialMode = GlassMaterialMode.Frosted;
    public const DockAppearanceMode DefaultDockAppearanceMode = DockAppearanceMode.Dark;
    public const DockDisplayMode DefaultDockDisplayMode = DockDisplayMode.Primary;

    public const double MinimumBottomMargin = 16;
    public const double MaximumBottomMargin = 100;
    public const int MinimumAutoHideDelayMilliseconds = 0;
    public const int MaximumAutoHideDelayMilliseconds = 10_000;
    public const int MinimumPeekDelayMilliseconds = 0;
    public const int MaximumPeekDelayMilliseconds = 30_000;
    public const double MinimumIconSize = 20;
    public const double MaximumIconSize = 52;
    public const double MinimumMagnificationScale = 1;
    public const double MaximumMagnificationScale = 1.6;
    public const double MinimumIconSpacing = 0;
    public const double MaximumIconSpacing = 20;
    public const double MinimumGlassBlurAmount = 0;
    public const double MaximumGlassBlurAmount = 60;
    public const double MinimumDockOpacity = 0.35;
    public const double MaximumDockOpacity = 1;
    public const double MinimumBorderThickness = 0;
    public const double MaximumBorderThickness = 2;
    public const double MinimumBorderOpacity = 0;
    public const double MaximumBorderOpacity = 1;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    public GlassVisualProfile? GlassVisuals { get; init; }
    public CustomGlassPreset[] CustomGlassPresets { get; init; } = [];
    public Guid? SelectedCustomGlassPreset { get; init; }
    public UtilityKind[] SelectedUtilities { get; init; } = [];
    public UtilityTheme UtilityTheme { get; init; } = UtilityTheme.Dark;
    public UtilityDisplayMode UtilityDisplayMode { get; init; } = UtilityDisplayMode.Individual;
    public bool SuppressNativeVolumeOsd { get; init; }
    public bool ShowMusicControlPill { get; init; }
    public AppIconStyle AppIconStyle { get; init; }
    public Dictionary<string, CustomAppIcon> CustomAppIcons { get; init; } = new(StringComparer.Ordinal);
    public bool LaunchAtStartup { get; init; } = DefaultLaunchAtStartup;
    public bool NotificationBadgesEnabled { get; init; } = DefaultNotificationBadgesEnabled;
    public bool SuppressWindowsTaskbar { get; init; } = true;
    public double BottomMargin { get; init; } = DefaultBottomMargin;
    public int AutoHideDelayMilliseconds { get; init; } = DefaultAutoHideDelayMilliseconds;
    public int PeekDelayMilliseconds { get; init; } = DefaultPeekDelayMilliseconds;
    public double IconSize { get; init; } = DefaultIconSize;
    public double MagnificationScale { get; init; } = DefaultMagnificationScale;
    public double IconSpacing { get; init; } = DefaultIconSpacing;
    public double GlassBlurAmount { get; init; } = DefaultGlassBlurAmount;
    public double DockOpacity { get; init; } = DefaultDockOpacity;
    public double BorderThickness { get; init; } = DefaultBorderThickness;
    public double BorderOpacity { get; init; } = DefaultBorderOpacity;
    public bool HoverWaveEnabled { get; init; } = DefaultHoverWaveEnabled;
    public bool HoverToExpandOnly { get; init; } = DefaultHoverToExpandOnly;
    public bool PinDock { get; init; } = DefaultPinDock;
    public double DockSize { get; init; } = .70;
    public GlassDock.Core.Desktop.PinnedDockPlacement PinnedPlacement { get; init; } = GlassDock.Core.Desktop.PinnedDockPlacement.BottomAttached;
    public double FloatingDockGap { get; init; } = 14;
    public double ClearRefractionStrength { get; init; } = DefaultClearRefractionStrength;
    public double SpecularHighlightAngle { get; init; } = DefaultSpecularHighlightAngle;
    public bool CircularHighlightsEnabled { get; init; } = DefaultCircularHighlightsEnabled;
    public bool ClearCircularHighlightsEnabled { get; init; } = true;
    public GlassMaterialMode GlassMaterialMode { get; init; } = DefaultGlassMaterialMode;
    public DockAppearanceMode DockAppearanceMode { get; init; } = DefaultDockAppearanceMode;
    public DockDisplayMode DockDisplayMode { get; init; } = DefaultDockDisplayMode;

    public static GlassDockSettings Normalize(GlassDockSettings? settings)
    {
        settings ??= new();

        var bottomMargin = double.IsFinite(settings.BottomMargin)
            ? Math.Clamp(settings.BottomMargin, MinimumBottomMargin, MaximumBottomMargin)
            : DefaultBottomMargin;

        var presets = (settings.CustomGlassPresets ?? []).Where(p => p is not null && p.Id != Guid.Empty)
            .DistinctBy(p => p.Id).Take(64).Select(p => p.Normalize()).ToArray();
        var utilities = UtilityDefinition.Normalize(settings.SelectedUtilities);

        return settings with
        {
            AppIconStyle = Enum.IsDefined(settings.AppIconStyle) ? settings.AppIconStyle : AppIconStyle.Original,
            CustomAppIcons = (settings.CustomAppIcons ?? new())
                .Where(pair => !string.IsNullOrWhiteSpace(pair.Key) && pair.Key.Length <= 4096 &&
                    pair.Value is not null && (pair.Value.UseOriginal || pair.Value.Asset != Guid.Empty))
                .Take(64).ToDictionary(pair => pair.Key, pair => pair.Value with
                {
                    Creator = (pair.Value.Creator ?? "").Trim() is var creator && creator.Length > 340
                        ? creator[..340] : creator
                }, StringComparer.Ordinal),
            SchemaVersion = CurrentSchemaVersion,
            SelectedUtilities = utilities.Length == 0 ? Array.Empty<UtilityKind>() :
                settings.SelectedUtilities is not null && utilities.SequenceEqual(settings.SelectedUtilities) ? settings.SelectedUtilities : utilities,
            UtilityTheme = Enum.IsDefined(settings.UtilityTheme) ? settings.UtilityTheme : UtilityTheme.Dark,
            UtilityDisplayMode = Enum.IsDefined(settings.UtilityDisplayMode) ? settings.UtilityDisplayMode : UtilityDisplayMode.Individual,
            GlassVisuals = settings.GlassVisuals?.Normalize(),
            CustomGlassPresets = presets.Length == 0 ? Array.Empty<CustomGlassPreset>() :
                settings.CustomGlassPresets is not null && presets.SequenceEqual(settings.CustomGlassPresets)
                ? settings.CustomGlassPresets : presets,
            DockSize = settings.DockSize is .8 or 1 ? settings.DockSize : .70,
            PinnedPlacement = Enum.IsDefined(settings.PinnedPlacement) ? settings.PinnedPlacement : GlassDock.Core.Desktop.PinnedDockPlacement.BottomAttached,
            FloatingDockGap = Bound(settings.FloatingDockGap, 8, 32, 14),
            ClearRefractionStrength = Bound(settings.ClearRefractionStrength, 0, 20, DefaultClearRefractionStrength),
            SpecularHighlightAngle = Bound(settings.SpecularHighlightAngle, 0, 360, DefaultSpecularHighlightAngle),
            BottomMargin = bottomMargin,
            AutoHideDelayMilliseconds = Math.Clamp(
                settings.AutoHideDelayMilliseconds,
                MinimumAutoHideDelayMilliseconds,
                MaximumAutoHideDelayMilliseconds),
            PeekDelayMilliseconds = Math.Clamp(
                settings.PeekDelayMilliseconds,
                MinimumPeekDelayMilliseconds,
                MaximumPeekDelayMilliseconds),
            IconSize = Bound(
                settings.IconSize,
                MinimumIconSize,
                MaximumIconSize,
                DefaultIconSize),
            MagnificationScale = Bound(
                settings.MagnificationScale,
                MinimumMagnificationScale,
                MaximumMagnificationScale,
                DefaultMagnificationScale),
            IconSpacing = Bound(
                settings.IconSpacing,
                MinimumIconSpacing,
                MaximumIconSpacing,
                DefaultIconSpacing),
            GlassBlurAmount = Bound(
                settings.GlassBlurAmount,
                MinimumGlassBlurAmount,
                MaximumGlassBlurAmount,
                DefaultGlassBlurAmount),
            DockOpacity = Bound(
                settings.DockOpacity,
                MinimumDockOpacity,
                MaximumDockOpacity,
                DefaultDockOpacity),
            BorderThickness = Bound(
                settings.BorderThickness,
                MinimumBorderThickness,
                MaximumBorderThickness,
                DefaultBorderThickness),
            BorderOpacity = Bound(
                settings.BorderOpacity,
                MinimumBorderOpacity,
                MaximumBorderOpacity,
                DefaultBorderOpacity),
            GlassMaterialMode = DockMaterialStylePresets.Normalize(settings.GlassMaterialMode),
            DockAppearanceMode = settings.DockAppearanceMode.Normalize(DefaultDockAppearanceMode),
            DockDisplayMode = Enum.IsDefined(settings.DockDisplayMode)
                ? settings.DockDisplayMode
                : DefaultDockDisplayMode
        };
    }

    private static double Bound(double value, double minimum, double maximum, double fallback) =>
        double.IsFinite(value) ? Math.Clamp(value, minimum, maximum) : fallback;
}
