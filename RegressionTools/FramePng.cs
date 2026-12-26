using SkiaSharp;

namespace RegressionTools;

/// <summary>
/// writes a rendered frame to a PNG file.
/// AI Assisted.
/// </summary>
internal static unsafe class FramePng
{
    public static void Save(void* buffer, int width, int height, string path)
    {
        SKImageInfo info = new(width, height, SKColorType.Bgra8888, SKAlphaType.Opaque);
        using SKImage image = SKImage.FromPixelCopy(info, (nint)buffer, info.RowBytes);
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        using FileStream stream = File.Create(path);
        data.SaveTo(stream);
    }
}
