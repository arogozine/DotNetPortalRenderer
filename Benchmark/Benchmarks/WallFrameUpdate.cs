using RenderingEngine.Snapshot;
using BenchmarkDotNet.Attributes;
using SoftwareRendererModels.Map;
using System.Numerics;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Mirrors;
using RenderingEngine.Rendering.Walls;

namespace Benchmark.Benchmarks;

// AI Assisted
// wall rotation and plane calculation for one player, over every wall of the map
[MemoryDiagnoser]
public class WallFrameUpdate
{
    private const int SectorCount = 8;
    private const int WallsPerSector = 64;

    private WallSelector _selector = null!;
    private MapSector[] _sectors = null!;
    private SectorTable _table;
    private Eye _eye;
    private int _frame;

    [GlobalSetup]
    public void Setup()
    {
        _selector = new WallSelector(CalculationResources.Create(640, 400));

        _sectors = [.. Enumerable.Range(0, SectorCount).Select(CreateSector)];

        var state = new SectorState(
            Floor: 0f, Ceiling: 128f, FloorTexture: null!, CeilingTexture: null!, FloorShade: 0, CeilingShade: 0, WallShade: 0,
            FloorSlope: null, CeilingSlope: null, FloorRotation: null, CeilingRotation: null, Settings: MapSectorSettings.None);
        _table = new SectorTable(_sectors, [.. Enumerable.Repeat(state, SectorCount)], new MirrorInfo?[SectorCount]);

        _eye = new Eye { Sin = 0f, Cos = 1f, X = 0f, Y = 0f, Z = 0f };
    }

    [Benchmark]
    public int RotateAndPlanWalls()
    {
        _selector.ResetFrame();
        _frame++;

        FrameContext frame = new(in _eye, _frame, 0f, in _table, [], 0);
        int visible = 0;

        foreach (MapSector sector in _sectors)
        {
            visible += _selector.CalculateRotatedWallsRelativeToPlayer(in frame, sector).Length;
        }

        return visible;
    }

    private static MapSector CreateSector(int id)
    {
        var walls = new MapWall[WallsPerSector];

        for (int i = 0; i < walls.Length; i++)
        {
            int wallId = (id * WallsPerSector) + i;

            walls[i] = new MapWall
            {
                Id = wallId,
                Index = wallId,
                PointA = Point(wallId),
                PointB = Point(wallId + 1),
                Neighbor = null,
                UpperTexture = null,
                MiddleTexture = null,
                LowerTexture = null
            };
        }

        return new MapSector(id, stateId: id, walls);
    }

    private static Vector2 Point(int index)
    {
        float angle = MathF.Tau * index / (SectorCount * WallsPerSector);
        float radius = 150f + (index % 7) * 30f;
        (float sin, float cos) = MathF.SinCos(angle);

        return new Vector2(cos * radius, 200f + sin * radius);
    }
}
