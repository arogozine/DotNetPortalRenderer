using BenchmarkDotNet.Attributes;
using System.Numerics;
using Loading.Common;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using Tooling;
using RenderingEngine;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Flats;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Textures;
using RenderingEngine.Rendering.Threading;
using RenderingEngine.Rendering.Walls;

namespace Benchmark.Benchmarks;

public enum FlatKind { Plain, Rotated, Sloped, Mirrored }

// AI Assisted
// one floor over the whole width of the screen
[SimpleJob(warmupCount: 6, iterationCount: 20)]
[DisassemblyDiagnoser(maxDepth: 3)]
[MemoryDiagnoser]
public unsafe class FlatRows
{
    private const int Width = 640;
    private const int Height = 400;

    private readonly BenchmarkMemory _memory = new();
    private ColumnBuffers _columns = null!;
    private DynamicAlignedMemoryPool _spriteCachePool = null!;
    private RenderThreadState _thread = null!;
    private FlatPass _flats = null!;
    private MapSector _sector = null!;
    private SectorTable _sectors;

    [Params(FlatKind.Plain, FlatKind.Rotated, FlatKind.Sloped, FlatKind.Mirrored)]
    public FlatKind Kind { get; set; }

    [Params(RowShape.Level, RowShape.Uneven, RowShape.SplitGroup)]
    public RowShape Shape { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _columns = new ColumnBuffers(Width);
        _spriteCachePool = DynamicAlignedMemoryPool.GeneratePool(Width, (int)SpriteCachePoolBucket.WindowBottom + 1);

        float* rowDistances = _memory.Allocate<float>(Height + 64);

        for (int y = 0; y < Height; y++)
        {
            int lower = (Height / 2) - y;
            rowDistances[y] = Height / (float)(lower == 0 ? 1 : lower);
        }

        var walls = new WallFrameBuffer();
        var resources = new FrameResources
        {
            PixelWidth = Width,
            PixelHeight = Height,
            Buffer = _memory.Allocate<uint>(Width * Height),
            Columns = _columns,
            ColumnAngles = null,  // only skies read them
            RowDistances = rowDistances,
            SpriteCacheMemoryPool = _spriteCachePool,
            WallFrames = walls,
            SpriteFrames = new SpriteFrameBuffer(),
            Textures = new TextureStore()
        };

        _columns.Window.Status.Fill(RenderColumnStatus.Calculated | RenderColumnStatus.NewRender);

        for (int x = 0; x < Width; x++)
        {
            (int top, int bottom) = RowShapes.Of(Shape, x);
            _columns.Window.CeilingStartPtr[x] = 0;
            _columns.Rows.BottomPtr[x] = top;
            _columns.Window.FloorEndPtr[x] = bottom;
        }

        (_sector, SectorState state) = CreateSector();

        // slopes read the walls as the view sees them
        foreach (MapWall wall in _sector.Walls)
        {
            ref WallFrame frame = ref walls.For(wall);
            frame.R1 = wall.PointA;
            frame.R2 = wall.PointB;
        }

        MirrorInfoOrNone(out var mirrors);
        _sectors = new SectorTable([_sector], [state], mirrors);
        _thread = new RenderThreadState(Width, new WallSelector(resources));
        _flats = new FlatPass(resources, new DoomRules(resources));
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _thread.Dispose();
        _spriteCachePool.Dispose();
        _columns.Dispose();
        _memory.Dispose();
    }

    [Benchmark]
    public void Floor()
    {
        var eye = new global::RenderingEngine.Snapshot.Eye { Sector = 0, Sin = 0.3f, Cos = 0.95f, X = 64f, Y = 64f, Z = 41f };
        var frame = new FrameContext(in eye, frame: 1, animationSeconds: 0f, in _sectors, [], 0);
        _flats.RenderFloorVector(in frame, _sector, 0, Width - 1, _thread.Scratch);
    }

    private void MirrorInfoOrNone(out global::RenderingEngine.Rendering.Mirrors.MirrorInfo?[] mirrors) =>
        mirrors =
        [
            Kind == FlatKind.Mirrored
                ? new global::RenderingEngine.Rendering.Mirrors.MirrorInfo { ViewId = 1, InverseTransform = Matrix3x2.CreateScale(-1f, 1f) }
                : null
        ];

    private (MapSector Sector, SectorState State) CreateSector()
    {
        var texture = new TextureInfoBuilder
        {
            Texture = new DoomTexture("floor", 64, 64, [.. Enumerable.Range(0, 64 * 64).Select(static i => new BGRA((uint)i | 0xFF000000))]),
            XOffset = 0,
            YOffset = 0,
            Alpha = 1f,
            XScale = null,
            YScale = null,
            Palette = 0,
            RenderingOptions = TextureRenderingOptions.None
        };

        var builder = new SectorBuilder
        {
            Id = 0,
            Settings = Kind switch
            {
                FlatKind.Rotated => MapSectorSettings.RotateFloor,
                FlatKind.Sloped => MapSectorSettings.SlopeFloor,
                _ => MapSectorSettings.None
            },
            Floor = 0,
            Ceiling = 128,
            FloorTexture = texture,
            CeilingTexture = texture,
            FloorShade = 255,
            CeilingShade = 255,
            WallShade = 255,
            RotationFloor = 0.6f,
            FloorSlope = 0.1f
        };

        Vector2[] corners = [new(384, 320), new(384, 0), new(0, 0), new(0, 256)];

        for (int i = 0; i < corners.Length; i++)
        {
            builder.Walls.Add(new LineBuilder
            {
                Id = i,
                PointA = corners[i],
                PointB = corners[(i + 1) % corners.Length],
                SectorTo = null,
                UpperTexture = null,
                MiddleTexture = null,
                LowerTexture = null,
                UpperShade = null,
                LowerShade = null
            });
        }

        int wallIndex = 0;

        return (builder.Build(0, ref wallIndex), builder.BuildState());
    }
}
