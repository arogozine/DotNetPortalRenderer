using SoftwareRendererModels;
using RenderingEngine;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Security.Cryptography;
using RenderingEngine.Rendering;
using SkiaSharp;

namespace RegressionTools;

// AI Assisted
// Renders fixed views of a real map and returns a hash line per frame.
internal static unsafe class FrameHash
{
    private const int Width = 640;
    private const int Height = 400;
    private const int AngleSteps = 16;

    public static string[] Render(Arguments arguments, string? dumpDirectory)
    {
        if (dumpDirectory is not null)
        {
            _ = Directory.CreateDirectory(dumpDirectory);
        }

        var session = new GameSession(arguments);
        IFrameRenderer renderer = session.ResourceType == GameResourceType.Doom
            ? new DoomRenderer(Width, Height, session.Assets, session.Textures) { Sprites = session.Map.Sprites, Sectors = session.Map.Sectors }
            : new BuildRenderer(Width, Height, session.Assets, session.Textures) { Sprites = session.Map.Sprites, Sectors = session.Map.Sectors };

        var lines = new List<string>();
        foreach ((float x, float y, float z, int sector, string label) in Viewpoints.Of(session))
        {
            for (int step = 0; step < AngleSteps; step++)
            {
                float angle = MathF.Tau * step / AngleSteps;
                (float sin, float cos) = MathF.SinCos(angle);

                foreach (float animation in new[] { 0f, 0.7f })
                {
                    var frame = new PlayerFrame
                    {
                        Sin = sin, Cos = cos, X = x, Y = y, Z = z, Sector = sector,
                        Angle = angle, Yaw = 0f, AnimationSeconds = animation
                    };

                    string view = $"{label} angle={step} anim={animation:F1}";

                    // a pixel the renderer leaves undrawn must not show the previous view
                    new Span<uint>(renderer.Buffer, Width * Height).Clear();

                    try
                    {
                        _ = renderer.DrawFrame(frame);
                    }
                    catch (ArgumentOutOfRangeException exception)
                    {
                        // a view the renderer cannot draw is a result to compare too
                        lines.Add($"{view} error={exception.TargetSite?.DeclaringType?.Name}.{exception.TargetSite?.Name}");
                        continue;
                    }

                    if (dumpDirectory is not null)
                    {
                        Save(renderer.Buffer, Path.Combine(dumpDirectory, $"{label}_{step}_{animation * 10:F0}.png"));
                    }

                    ReadOnlySpan<byte> pixels = new(renderer.Buffer, Width * Height * sizeof(uint));
                    lines.Add($"{view} sha={Convert.ToHexString(SHA256.HashData(pixels))}");
                }
            }
        }

        (renderer as IDisposable)?.Dispose();
        return [.. lines];
    }

    private static void Save(void* buffer, string path)
    {
        SKImageInfo info = new(Width, Height, SKColorType.Bgra8888, SKAlphaType.Opaque);
        using SKImage image = SKImage.FromPixelCopy(info, (nint)buffer, info.RowBytes);
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        using FileStream stream = File.Create(path);
        data.SaveTo(stream);
    }
}
