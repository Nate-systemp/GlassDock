using System.Runtime.InteropServices;
using Windows.System.Power;

namespace GlassDock.Windows.Desktop;

public readonly record struct BatteryReading(bool Present, int? Percent, bool Charging)
{
    public string Description => !Present ? "No battery detected" : Percent is not { } value ? "Battery level unavailable" :
        Charging ? $"Battery {value}%, charging" : $"Battery {value}%";
}

public sealed class SystemBatteryMonitor : IDisposable
{
    private bool enabled;
    public event EventHandler? Changed;

    public static BatteryReading Read()
    {
        try
        {
            var status = PowerManager.BatteryStatus;
            if (status == BatteryStatus.NotPresent) return default;
            var percent = PowerManager.RemainingChargePercent;
            return new(true, percent is >= 0 and <= 100 ? percent : null, status == BatteryStatus.Charging);
        }
        catch (Exception error) when (error is COMException or UnauthorizedAccessException or NotSupportedException or InvalidOperationException)
        {
            return default;
        }
    }

    public void SetEnabled(bool value)
    {
        if (enabled == value) return;
        if (!value)
        {
            enabled = false;
            PowerManager.BatteryStatusChanged -= PowerChanged;
            PowerManager.RemainingChargePercentChanged -= PowerChanged;
            return;
        }

        try
        {
            PowerManager.BatteryStatusChanged += PowerChanged;
            try { PowerManager.RemainingChargePercentChanged += PowerChanged; }
            catch { PowerManager.BatteryStatusChanged -= PowerChanged; throw; }
            enabled = true;
        }
        catch (Exception error) when (error is COMException or UnauthorizedAccessException or NotSupportedException or InvalidOperationException) { }
    }

    private void PowerChanged(object? sender, object args) => Changed?.Invoke(this, EventArgs.Empty);

    public void Dispose() => SetEnabled(false);
}
