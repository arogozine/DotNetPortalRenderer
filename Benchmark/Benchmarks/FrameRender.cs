using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;
using RenderingEngine;
using RenderingEngine.Rendering;
using SoftwareRendererModels;
using SoftwareRendererModels.RenderState;

namespace Benchmark.Benchmarks;

// AI Assisted
// time per frame on real maps. Set DPR_IWAD (doom IWAD file) and DPR_GRP (Duke GRP folder).
[SimpleJob(warmupCount: 6, iterationCount: 20)]
public unsafe class FrameRender
{
    private const int Width = 640;
    private const int Height = 400;
    private const int AngleSteps = 16;
    private const int SpriteViewpoints = 4;
    private const int Frames = (SpriteViewpoints + 1) * AngleSteps;

    private IFrameRenderer _renderer = null!;
    private PlayerFrame[] _views = null!;

    [Params("MAP01", "MAP10", "E1L1")]
    public string Map { get; set; } = null!;

    [GlobalSetup]
    public void Setup()
    {
        bool isDoom = Map.StartsWith("MAP", StringComparison.Ordinal);
        string variable = isDoom ? "DPR_IWAD" : "DPR_GRP";
        string path = Environment.GetEnvironmentVariable(variable) ?? throw new InvalidOperationException($"Set {variable}");

        var session = new GameSession(new Arguments { IWad = isDoom ? path : null, PWad = null, DukePath = isDoom ? null : path, Map = Map });
        _renderer = isDoom
            ? new DoomRenderer(Width, Height, session.Assets, session.Textures) { Sprites = session.Map.Sprites, Sectors = session.Map.Sectors }
            : new BuildRenderer(Width, Height, session.Assets, session.Textures) { Sprites = session.Map.Sprites, Sectors = session.Map.Sectors };
        _views = CreateViews(session);

        RenderViews();
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        (_renderer as IDisposable)?.Dispose();
    }

    [Benchmark(OperationsPerInvoke = Frames)]
    public void RenderViews()
    {
        foreach (PlayerFrame view in _views)
        {
            _ = _renderer.DrawFrame(view);
        }
    }

    // the player spawn and the places in front of the first sprites, turning a full circle at each
    private static PlayerFrame[] CreateViews(GameSession session)
    {
        (float spawnX, float spawnY, float z) = session.Player.Where;

        var places = session.Map.Sprites
            .Where(static s => s.SectorId >= 0)
            .Take(SpriteViewpoints)
            .Select(static s => (X: s.Location.X, Y: s.Location.Y - 96f, Sector: s.SectorId))
            .Prepend((X: spawnX, Y: spawnY, Sector: session.Player.Sector));

        return places.SelectMany(place => Enumerable.Range(0, AngleSteps).Select(step =>
        {
            float angle = MathF.Tau * step / AngleSteps;
            (float sin, float cos) = MathF.SinCos(angle);

            return new PlayerFrame { Sin = sin, Cos = cos, X = place.X, Y = place.Y, Z = z, Sector = place.Sector, Angle = angle };
        })).ToArray();
    }
}
