using GlassDock.Core.Desktop;
using Xunit;

namespace GlassDock.Core.Tests;

public sealed class BluetoothListGeometryTests
{
    [Theory]
    [InlineData(0, 1000, 0)]
    [InlineData(3, 1000, 108)]
    [InlineData(10, 1000, 180)]
    [InlineData(10, 120, 120)]
    public void Viewport_fits_devices_without_exceeding_five_rows_or_available_space(int count, double available, double expected) =>
        Assert.Equal(expected, BluetoothListGeometry.ViewportHeight(count, available));

    [Fact]
    public void Edges_fade_continuously_and_reverse_without_history()
    {
        Assert.Equal(1, BluetoothListGeometry.EdgeProgress(0, 36, 0, 180));
        Assert.Equal(.5, BluetoothListGeometry.EdgeProgress(0, 36, 18, 180));
        Assert.Equal(0, BluetoothListGeometry.EdgeProgress(0, 36, 36, 180));
        Assert.Equal(.5, BluetoothListGeometry.EdgeProgress(180, 36, 18, 180));
        Assert.Equal(1, BluetoothListGeometry.EdgeProgress(0, 120, 18, 180));
        Assert.Equal(.5, BluetoothListGeometry.EdgeProgress(0, 36, 18, 180));
    }
}
