using RenderingEngine.Snapshot;
using RenderingEngine;
using System.Security.Cryptography;
using RenderingEngine.Rendering;
using Loading;
using RenderingEngine.Rendering.Textures;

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

        var session = new GameSession(GameLoader.Load(arguments));
        using PortalRenderer renderer = PortalRenderer.Create(session.ResourceType, session.Map, new TextureStore(), Width, Height);
        var snapshot = new FrameSnapshot();
        session.CaptureInto(snapshot);

        var lines = new List<string>();
        foreach ((float x, float y, float z, int sector, string label) in Viewpoints.Of(session))
        {
            for (int step = 0; step < AngleSteps; step++)
            {
                float angle = MathF.Tau * step / AngleSteps;
                (float sin, float cos) = MathF.SinCos(angle);

                foreach (float animation in new[] { 0f, 0.7f })
                {
                    snapshot.AnimationSeconds = animation;
                    snapshot.Eye = new Eye
                    {
                        Sin = sin, Cos = cos, X = x, Y = y, Z = z, Sector = sector,
                        Angle = angle, Yaw = 0f
                    };

                    string view = $"{label} angle={step} anim={animation:F1}";

                    // a pixel the renderer leaves undrawn must not show the previous view
                    new Span<uint>(renderer.Buffer, Width * Height).Clear();

                    try
                    {
                        _ = renderer.DrawFrame(snapshot);
                    }
                    catch (ArgumentOutOfRangeException exception)
                    {
                        // a view the renderer cannot draw is a result to compare too
                        lines.Add($"{view} error={exception.TargetSite?.DeclaringType?.Name}.{exception.TargetSite?.Name}");
                        continue;
                    }

                    if (dumpDirectory is not null)
                    {
                        FramePng.Save(renderer.Buffer, Width, Height, Path.Combine(dumpDirectory, $"{label}_{step}_{animation * 10:F0}.png"));
                    }

                    ReadOnlySpan<byte> pixels = new(renderer.Buffer, Width * Height * sizeof(uint));
                    lines.Add($"{view} sha={Convert.ToHexString(SHA256.HashData(pixels))}");
                }
            }
        }

        return [.. lines];
    }
}
