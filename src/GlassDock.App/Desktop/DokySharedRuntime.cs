using GlassDock.Core.Applications;
using GlassDock.Windows.Applications;
using GlassDock.Windows.Desktop;

namespace GlassDock.App.Desktop;

internal sealed class DokySharedRuntime : IDisposable
{
    private bool disposed;

    public WindowsApplicationService Applications { get; } = new();
    public GlassDock.Windows.Desktop.WifiUtilityService Wifi { get; } = new();
    public GlassDock.Windows.Desktop.BluetoothUtilityService Bluetooth { get; } = new();
    public GlassDock.Windows.Desktop.AirplaneModeUtilityService AirplaneMode { get; } = new();
    public GlassDock.Windows.Desktop.NightLightUtilityService NightLight { get; } = new();
    public GlassDock.Windows.Desktop.EnergySaverUtilityService EnergySaver { get; } = new();
    public GlassDock.Windows.Desktop.DndUtilityService DoNotDisturb { get; } = new();
    public GlassDock.Windows.Desktop.MasterVolumeService Volume { get; } = new();
    public GlassDock.Windows.Desktop.BrightnessService Brightness { get; } = new();
    public SystemBatteryMonitor Battery { get; } = new();
    public MusicSessionService? Music { get; private set; }
    public WindowsToastBadgeProvider WindowsToastBadges { get; } = new();
    public BadgeCoordinator Badges { get; }

    public DokySharedRuntime()
    {
        Badges = new BadgeCoordinator(new[] { WindowsToastBadges });
    }

    public void StartApplications()
    {
        if (disposed) return;
        Applications.Start();
    }

    public void SetMusicControls(bool enabled)
    {
        if (disposed || enabled == (Music is not null)) return;
        Music?.Dispose();
        Music = enabled ? new(SynchronizationContext.Current!) : null;
        if (Music is { } service) _ = service.StartAsync();
    }

    public Task SetNotificationBadgesAsync(bool enabled, bool requestPermission = false)
    {
        if (disposed) return Task.CompletedTask;
        if (!enabled)
        {
            Badges.Stop();
            return Task.CompletedTask;
        }

        return Badges.StartAsync(requestPermission);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Wifi.Dispose();
        Bluetooth.Dispose();
        AirplaneMode.Dispose();
        NightLight.Dispose();
        EnergySaver.Dispose();
        DoNotDisturb.Dispose();
        Volume.Dispose();
        Brightness.Dispose();
        Battery.Dispose();
        Music?.Dispose();
        Music = null;
        Badges.Dispose();
        Applications.Dispose();
    }
}
