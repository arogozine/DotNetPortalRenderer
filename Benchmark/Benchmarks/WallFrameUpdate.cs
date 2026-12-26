using RenderingEngine.Snapshot;
using BenchmarkDotNet.Attributes;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Rendering;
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
    private RenderableSector[] _sectors = null!;
    private Eye _eye;
    private int _frame;

    [GlobalSetup]
    public void Setup()
    {
        _selector = new WallSelector(CalculationResources.Create(640, 400));

        List<SectorDefinition> definitions = new(SectorCount);

        for (int s = 0; s < SectorCount; s++)
        {
            definitions.Add(CreateSectorDefinition(s));
        }

        _sectors = RenderableMap.CreateSectors(definitions);

        _eye = new Eye { Sin = 0f, Cos = 1f, X = 0f, Y = 0f, Z = 0f };
    }

    [Benchmark]
    public int RotateAndPlanWalls()
    {
        _selector.ResetFrame();
        _frame++;

        FrameContext frame = new(in _eye, _frame, 0f, _sectors, [], 0);
        int visible = 0;

        foreach (RenderableSector sector in _sectors)
        {
            visible += _selector.CalculateRotatedWallsRelativeToPlayer(in frame, sector).Length;
        }

        return visible;
    }

    private static SectorDefinition CreateSectorDefinition(int id)
    {
        var sector = new SectorDefinition
        {
            Id = id,
            Settings = MapSectorSettings.None,
            Floor = 0,
            Ceiling = 128,
            FloorTexture = null!,
            CeilingTexture = null!,
            FloorShade = 0,
            CeilingShade = 0,
        };

        for (int i = 0; i < WallsPerSector; i++)
        {
            int lineId = (id * WallsPerSector) + i;
            Vector2 a = Point(lineId);
            Vector2 b = Point(lineId + 1);

            sector.Walls.Add(new LineDefinition
            {
                Id = lineId,
                PointA = new LineVector(lineId, a),
                PointB = new LineVector(lineId + 1, b),
                SectorTo = null,
                UpperTexture = null,
                MiddleTexture = null,
                LowerTexture = null,
                UpperShade = 0,
                LowerShade = 0,
            });
        }

        return sector;
    }

    private static Vector2 Point(int index)
    {
        float angle = MathF.Tau * index / (SectorCount * WallsPerSector);
        float radius = 150f + (index % 7) * 30f;
        (float sin, float cos) = MathF.SinCos(angle);

        return new Vector2(cos * radius, 200f + sin * radius);
    }
}
