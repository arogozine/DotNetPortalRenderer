using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Walls;
using SoftwareRendererModels.Map;
using System.Numerics;

namespace Tests.RenderingEngine.Rendering.Walls;

/// <summary>
/// AI Assisted
/// </summary>
public unsafe class WallColumnMathTests
{
    private const int Width = 64;

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, Width - 1)]
    [InlineData(3, Width - 2)]
    public void CalculateNewFloorCeiling_CrossedPortal_LeavesAnEmptyWindow(int from, int to)
    {
        using ColumnBuffers columns = CreateColumns(portalTop: 125, portalBottom: 124);

        CreateMath(columns).CalculateNewFloorCeiling(from, to);

        for (int x = from; x <= to; x++)
        {
            Assert.Equal((125, 125), (columns.Window.CeilingStart[x], columns.Window.FloorEnd[x]));
        }
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, Width - 1)]
    [InlineData(3, Width - 2)]
    public void CalculateNewFloorCeiling_OpenPortal_TakesItsRows(int from, int to)
    {
        using ColumnBuffers columns = CreateColumns(portalTop: 50, portalBottom: 124);

        CreateMath(columns).CalculateNewFloorCeiling(from, to);

        for (int x = from; x <= to; x++)
        {
            Assert.Equal((50, 124), (columns.Window.CeilingStart[x], columns.Window.FloorEnd[x]));
        }
    }

    // the floor behind the wall rises or falls along it, from 0 to 128 in front
    [Theory]
    [InlineData(0f, 0.5f, true)]
    [InlineData(0f, 2f, true)]
    [InlineData(128f, -2f, true)]
    [InlineData(128f, 2f, false)]
    public void CalculateCanRenderPortalWall_SlopedNeighbor_IsOpenWhenEitherEndIs(float floorAtFirstEnd, float risePerUnit, bool open)
    {
        MapWall wall = WallTestFactory.CreateIndexedWall(0, new Vector2(0f, 100f), new Vector2(100f, 100f), sectorTo: 1);
        MapSector near = WallTestFactory.CreateSector(0, wall);
        MapSector far = WallTestFactory.CreateSector(1);
        SectorState sloped = TestSectors.Flat with { Floor = floorAtFirstEnd, Ceiling = 512f, FloorSlope = -risePerUnit, Settings = MapSectorSettings.SlopeFloor };
        SectorTable sectors = TestSectors.Table((near, TestSectors.Flat), (far, sloped));

        var walls = new WallFrameBuffer();
        WallTestFactory.Rotate(wall, walls);
        ref WallFrame frame = ref walls.For(wall);
        frame.NeighborSlopeRef1 = new Vector2(0f, 100f);
        frame.NeighborSlopeRef2 = new Vector2(0f, 200f);

        using ColumnBuffers columns = new(Width);

        Assert.Equal(open, CreateMath(columns, walls).CalculateCanRenderPortalWall(in sectors, wall).HasOpening);
    }

    private static ColumnBuffers CreateColumns(int portalTop, int portalBottom)
    {
        ColumnBuffers columns = new(Width);
        columns.Reset(200);
        columns.Window.Status.Fill(RenderColumnStatus.Calculated | RenderColumnStatus.CanRenderWall);
        columns.Rows.PortalTop.Fill(portalTop);
        columns.Rows.PortalBottom.Fill(portalBottom);
        return columns;
    }

    private static WallColumnMath CreateMath(ColumnBuffers columns, WallFrameBuffer? walls = null) => new(new FrameResources
    {
        PixelWidth = Width,
        PixelHeight = 200,
        Buffer = null,
        Columns = columns,
        ColumnAngles = null,
        RowDistances = null,
        SpriteCacheMemoryPool = null!,
        WallFrames = walls!,
        SpriteFrames = null!,
        Textures = null!
    });
}
