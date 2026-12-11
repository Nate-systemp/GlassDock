using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using GlassDock.Core.Applications;
using GlassDock.Windows.Settings;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace GlassDock.Windows.Applications;

public static class CustomAppIconFiles
{
    private const int MaxSize = 256;
    private static string DirectoryPath => Path.Combine(DokyUserData.DirectoryPath, "app-icons");
    private static string AssetPath(Guid asset) => Path.Combine(DirectoryPath, asset.ToString("N") + ".bgra");

    public static async Task<ApplicationIcon> DecodePngAsync(byte[] png, int maxSize, CancellationToken cancellationToken)
    {
        using var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(png.AsBuffer()).AsTask(cancellationToken);
        stream.Seek(0);
        var decoder = await BitmapDecoder.CreateAsync(BitmapDecoder.PngDecoderId, stream).AsTask(cancellationToken);
        if (decoder.PixelWidth is 0 or > 2048 || decoder.PixelHeight is 0 or > 2048)
            throw new InvalidDataException("Icon dimensions are unsupported.");

        var scale = Math.Min(1d, (double)Math.Clamp(maxSize, 1, MaxSize) / Math.Max(decoder.PixelWidth, decoder.PixelHeight));
        var width = (uint)Math.Max(1, Math.Round(decoder.PixelWidth * scale));
        var height = (uint)Math.Max(1, Math.Round(decoder.PixelHeight * scale));
        var transform = new BitmapTransform { ScaledWidth = width, ScaledHeight = height,
            InterpolationMode = BitmapInterpolationMode.Fant };
        var pixels = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied,
            transform, ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.ColorManageToSRgb).AsTask(cancellationToken);
        var icon = new ApplicationIcon((int)width, (int)height, pixels.DetachPixelData());
        if (!ApplicationIconFallback.HasArtwork(icon)) throw new InvalidDataException("The downloaded icon is blank.");
        return icon;
    }

    public static async Task<Guid> SaveAsync(byte[] png, CancellationToken cancellationToken)
    {
        var icon = await DecodePngAsync(png, MaxSize, cancellationToken);
        var asset = Guid.NewGuid();
        Directory.CreateDirectory(DirectoryPath);
        try
        {
            await using var file = new FileStream(AssetPath(asset), FileMode.CreateNew, FileAccess.Write,
                FileShare.None, 4096, FileOptions.Asynchronous);
            var header = new byte[8];
            BinaryPrimitives.WriteInt32LittleEndian(header, icon.Width);
            BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(4), icon.Height);
            await file.WriteAsync(header, cancellationToken);
            await file.WriteAsync(icon.Pixels, cancellationToken);
            return asset;
        }
        catch
        {
            Delete(asset);
            throw;
        }
    }

    internal static ApplicationIcon? TryLoad(Guid asset)
    {
        try
        {
            using var file = File.OpenRead(AssetPath(asset));
            if (file.Length is < 12 or > 8 + MaxSize * MaxSize * 4) return null;
            Span<byte> header = stackalloc byte[8];
            file.ReadExactly(header);
            var width = BinaryPrimitives.ReadInt32LittleEndian(header);
            var height = BinaryPrimitives.ReadInt32LittleEndian(header[4..]);
            if (width is < 1 or > MaxSize || height is < 1 or > MaxSize || file.Length != 8 + width * height * 4)
                return null;
            var pixels = new byte[width * height * 4];
            file.ReadExactly(pixels);
            var icon = new ApplicationIcon(width, height, pixels);
            return ApplicationIconFallback.HasArtwork(icon) ? icon : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or COMException) { return null; }
    }

    public static void Delete(Guid asset)
    {
        try { File.Delete(AssetPath(asset)); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }
}
