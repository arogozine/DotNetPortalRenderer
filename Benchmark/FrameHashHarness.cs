using RenderingEngine;
using RenderingEngine.Engine.Renderer;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Security.Cryptography;
using System.Text;

namespace Benchmark;

// AI Assisted: temporary before/after check. Renders fixed views of a real map and writes a hash per frame.
internal static unsafe class FrameHashHarness
{
    private const int Width = 640;
    private const int Height = 400;
    private const int AngleSteps = 16;

    public static void Run(string outputPath, Arguments arguments)
    {
        var session = new GameSession(arguments);
        IFrameRenderer renderer = session.ResourceType == GameResourceType.Doom
            ? new DoomRenderer(Width, Height, session.Assets) { Sprites = session.Map.Sprites, Sectors = session.Map.Sectors }
            : new BuildRenderer(Width, Height, session.Assets) { Sprites = session.Map.Sprites, Sectors = session.Map.Sectors };

        var lines = new StringBuilder();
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

                    _ = renderer.DrawFrame(frame);

                    ReadOnlySpan<byte> pixels = new(renderer.Buffer, Width * Height * sizeof(uint));
                    lines.AppendLine($"{label} angle={step} anim={animation:F1} sha={Convert.ToHexString(SHA256.HashData(pixels))}");
                }
            }
        }

        File.WriteAllText(outputPath, lines.ToString());
        (renderer as IDisposable)?.Dispose();
    }

    private static IEnumerable<(float X, float Y, float Z, int Sector, string Label)> Viewpoints(GameSession session)
    {
        (float sx, float sy, float sz) = session.Player.Where;
        yield return (sx, sy, sz, session.Player.Sector, "spawn");

        foreach (RenderableSprite sprite in session.Map.Sprites.Where(s => s.SectorId >= 0).Take(4))
        {
            yield return (sprite.Location.X, sprite.Location.Y - 96f, sz, sprite.SectorId, $"sprite{sprite.Id}");
        }
    }
}
