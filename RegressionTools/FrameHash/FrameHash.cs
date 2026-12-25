using SoftwareRendererModels;
using RenderingEngine;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Security.Cryptography;
using RenderingEngine.Rendering;
using RenderingEngine.Simulation;
using SkiaSharp;
using System.Numerics;

namespace RegressionTools;

// AI Assisted
// Renders fixed views of a real map and returns a hash line per frame.
internal static unsafe class FrameHash
{
    private const int Width = 640;
    private const int Height = 400;
    private const int AngleSteps = 16;
    private const int SpriteViewpoints = 48;
    private const float ViewDistance = 96f;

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
        foreach ((float x, float y, float z, int sector, string label) in Viewpoints(session))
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

    private static IEnumerable<(float X, float Y, float Z, int Sector, string Label)> Viewpoints(GameSession session)
    {
        (float sx, float sy, float sz) = session.Player.Where;
        yield return (sx, sy, sz, session.Player.Sector, "spawn");

        // sprites spread over the whole map, each seen from the four sides
        RenderableSprite[] sprites = session.Map.Sprites.Where(static s => s.SectorId >= 0).ToArray();
        int stride = Math.Max(1, sprites.Length / SpriteViewpoints);
        Vector2[] sides = [new(0f, -ViewDistance), new(ViewDistance, 0f), new(0f, ViewDistance), new(-ViewDistance, 0f)];

        for (int i = 0; i < sprites.Length; i += stride)
        {
            RenderableSprite sprite = sprites[i];
            Vector2 eye = sprite.Location + sides[i / stride % sides.Length];

            if (SectorLocator.FindConnected(session.Map.Sectors, sprite.SectorId, eye) is not { } sector)
            {
                continue;
            }

            float z = session.Map.Sectors[sector].Floor + EngineConstants.PlayerHeight;

            yield return (eye.X, eye.Y, z, sector, $"sprite{i}");
        }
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
