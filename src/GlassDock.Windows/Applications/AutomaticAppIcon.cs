using GlassDock.Core.Applications;

namespace GlassDock.Windows.Applications;

internal static class AutomaticAppIcon
{
    private const int Size = 96;

    internal static ApplicationIcon Create(ApplicationIcon source)
    {
        if (!ApplicationIconFallback.HasArtwork(source)) source = ApplicationIconFallback.Visible(null);
        var left = source.Width;
        var top = source.Height;
        var right = 0;
        var bottom = 0;
        double blue = 0, green = 0, red = 0, weight = 0, brightness = 0, coverage = 0;
        for (var y = 0; y < source.Height; y++)
        for (var x = 0; x < source.Width; x++)
        {
            var i = (y * source.Width + x) * 4;
            var alpha = source.Pixels[i + 3];
            if (alpha == 0) continue;
            left = Math.Min(left, x); top = Math.Min(top, y);
            right = Math.Max(right, x); bottom = Math.Max(bottom, y);
            if (alpha < 128) continue;
            var b = source.Pixels[i] / (double)alpha;
            var g = source.Pixels[i + 1] / (double)alpha;
            var r = source.Pixels[i + 2] / (double)alpha;
            var saturation = Math.Max(b, Math.Max(g, r)) - Math.Min(b, Math.Min(g, r));
            blue += b * saturation; green += g * saturation; red += r * saturation; weight += saturation;
            brightness += .0722 * b + .7152 * g + .2126 * r; coverage++;
        }

        // Light artwork gets a dark tile. Dark artwork gets a light tile with its own accent color.
        var dark = coverage != 0 && brightness / coverage > .55;
        var glyphScale = 70d / Math.Max(right - left + 1, bottom - top + 1);
        var centreX = (left + right) / 2d;
        var centreY = (top + bottom) / 2d;
        var pixels = new byte[Size * Size * 4];
        for (var y = 0; y < Size; y++)
        for (var x = 0; x < Size; x++)
        {
            var distance = TileDistance(x + .5 - Size / 2d, y + .5 - Size / 2d);
            var tileAlpha = Math.Clamp(.5 - distance, 0, 1);
            var shadow = .24 * Math.Clamp(1 - Math.Max(0, TileDistance(x + .5 - Size / 2d, y - 1.5 - Size / 2d)) / 3, 0, 1);
            var line = Math.Clamp(1 - Math.Abs(distance + .65), 0, 1);
            var baseColor = (dark ? 29 : 227) + (dark ? 21 : 16) * (1 - y / (double)Size);
            var offset = (y * Size + x) * 4;
            pixels[offset] = TileChannel(blue, .67);
            pixels[offset + 1] = TileChannel(green, .53);
            pixels[offset + 2] = TileChannel(red, .42);
            pixels[offset + 3] = (byte)Math.Round(255 * (tileAlpha + shadow * (1 - tileAlpha)));

            byte TileChannel(double sum, double neutral)
            {
                var accent = weight > .01 ? sum / weight : neutral;
                var color = dark ? baseColor + 43 * accent : baseColor - 29 * (1 - accent);
                return (byte)Math.Round(Math.Min(255, color + (dark ? 25 : 30) * line) * tileAlpha);
            }

            var sx = centreX + (x + .5 - Size / 2d) / glyphScale;
            var sy = centreY + (y + .5 - Size / 2d) / glyphScale;
            if (sx <= left - 1 || sx >= right + 1 || sy <= top - 1 || sy >= bottom + 1) continue;
            var x0 = (int)Math.Floor(sx);
            var y0 = (int)Math.Floor(sy);
            var fx = sx - x0;
            var fy = sy - y0;
            double Sample(int channel) =>
                (Pixel(x0, y0, channel) * (1 - fx) + Pixel(x0 + 1, y0, channel) * fx) * (1 - fy) +
                (Pixel(x0, y0 + 1, channel) * (1 - fx) + Pixel(x0 + 1, y0 + 1, channel) * fx) * fy;
            var alpha = Sample(3) / 255;
            for (var channel = 0; channel < 4; channel++)
                pixels[offset + channel] = (byte)Math.Clamp(Math.Round(Sample(channel) + pixels[offset + channel] * (1 - alpha)), 0, 255);
        }
        return new(Size, Size, pixels);

        byte Pixel(int x, int y, int channel) => x >= left && x <= right && y >= top && y <= bottom
            ? source.Pixels[(y * source.Width + x) * 4 + channel] : (byte)0;
    }

    private static double TileDistance(double x, double y)
    {
        var edgeX = Math.Abs(x) - 22;
        var edgeY = Math.Abs(y) - 22;
        var outsideX = Math.Max(0, edgeX);
        var outsideY = Math.Max(0, edgeY);
        return Math.Sqrt(outsideX * outsideX + outsideY * outsideY) + Math.Min(0, Math.Max(edgeX, edgeY)) - 20;
    }
}
