using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Walls;

namespace Tests.RenderingEngine.Rendering.Walls;

// AI Assisted
public class WallPlaneProjectionTests
{
    private const int Width = WallTestFactory.Width;

    private readonly RenderContext _context = new();

    private WallPlaneProjection Projection() => new(WallTestFactory.Width, WallTestFactory.Height, _context);

    private ref WallFrame F(RenderableWall wall) => ref _context.WallFrames.For(wall);

    private RenderableWall Rotate(RenderableWall wall) => WallTestFactory.Rotate(wall, _context.WallFrames);

    private static float ScreenXToWorldX(float screenX, float depth) => (screenX - (Width / 2f)) / (Width / 2f) * depth;

    private RenderableWall[] BuildChain(RenderableSector sector, params Vector2[] points)
    {
        var walls = new RenderableWall[points.Length - 1];

        for (int i = 0; i < walls.Length; i++)
        {
            walls[i] = Rotate(WallTestFactory.CreateWall(sector, i, points[i], points[i + 1]));
        }

        return walls;
    }

    private void CalculatePlanes(RenderableWall[] walls)
    {
        WallPlaneProjection projection = Projection();

        foreach (RenderableWall wall in walls)
        {
            projection.CalculateWallPlane(wall, ref F(wall), 0f, 0f);
        }
    }

    [Fact]
    public void CalculateWallPlane_FlatChainSharingVertices_OwnsEveryColumnExactlyOnce()
    {
        RenderableSector sector = WallTestFactory.CreateSector();
        const int segments = 7;
        var points = new Vector2[segments + 1];

        for (int i = 0; i <= segments; i++)
        {
            points[i] = new Vector2(-10f + (20f * i / segments), 10f);
        }

        RenderableWall[] walls = BuildChain(sector, points);
        CalculatePlanes(walls);

        var owners = new int[Width];

        foreach (RenderableWall wall in walls)
        {
            Assert.True(F(wall).IntersectsView);

            for (int x = F(wall).XLeft; x <= F(wall).XRight; x++)
            {
                owners[x]++;
            }
        }

        Assert.All(owners, count => Assert.Equal(1, count));
        Assert.Equal(0, F(walls[0]).XLeft);
        Assert.Equal(Width - 1, F(walls[^1]).XRight);
    }

    [Fact]
    public void CalculateWallPlane_AdjacentWalls_NeverShareAColumnAndLeaveNoGap()
    {
        RenderableSector sector = WallTestFactory.CreateSector();
        RenderableWall[] walls = BuildChain(sector,
            new Vector2(-8.3f, 6.1f), new Vector2(-3.7f, 9.2f), new Vector2(0.13f, 7.9f),
            new Vector2(2.9f, 10.4f), new Vector2(7.7f, 12.6f));

        CalculatePlanes(walls);

        for (int i = 0; i < walls.Length - 1; i++)
        {
            Assert.True(F(walls[i]).IntersectsView && F(walls[i + 1]).IntersectsView);
            Assert.True(F(walls[i]).XRight < F(walls[i + 1]).XLeft);
            Assert.Equal(F(walls[i]).XRight + 1, F(walls[i + 1]).XLeft);
        }
    }

    [Fact]
    public void CalculateWallPlane_WallNarrowerThanAColumn_DoesNotIntersectView()
    {
        RenderableSector sector = WallTestFactory.CreateSector();
        RenderableWall wall = Rotate(WallTestFactory.CreateWall(sector, 0,
            new Vector2(ScreenXToWorldX(320.2f, 10f), 10f), new Vector2(ScreenXToWorldX(320.7f, 10f), 10f)));

        CalculatePlanes([wall]);

        Assert.False(F(wall).IntersectsView);
    }

    [Fact]
    public void CalculateWallPlane_WallSpanningOneColumnCentre_OwnsExactlyThatColumn()
    {
        RenderableSector sector = WallTestFactory.CreateSector();
        RenderableWall wall = Rotate(WallTestFactory.CreateWall(sector, 0,
            new Vector2(ScreenXToWorldX(320.5f, 10f), 10f), new Vector2(ScreenXToWorldX(321.5f, 10f), 10f)));

        CalculatePlanes([wall]);

        Assert.True(F(wall).IntersectsView);
        Assert.Equal(321, F(wall).XLeft);
        Assert.Equal(321, F(wall).XRight);
    }

    [Fact]
    public void CalculateWallPlane_WallBeyondViewEdges_ClampsToScreen()
    {
        RenderableSector sector = WallTestFactory.CreateSector();
        RenderableWall wall = Rotate(WallTestFactory.CreateWall(sector, 0,
            new Vector2(-40f, 10f), new Vector2(40f, 10f)));

        CalculatePlanes([wall]);

        Assert.True(F(wall).IntersectsView);
        Assert.Equal(0, F(wall).XLeft);
        Assert.Equal(Width - 1, F(wall).XRight);
    }

    [Fact]
    public void CalculateWallPlane_ClippedEndpoints_LieOnTheWallAtTheOwnedColumnRays()
    {
        RenderableSector sector = WallTestFactory.CreateSector();
        var a = new Vector2(-5f, 8f);
        var b = new Vector2(5f, 16f);
        RenderableWall wall = Rotate(WallTestFactory.CreateWall(sector, 0, a, b));

        CalculatePlanes([wall]);

        Assert.True(F(wall).IntersectsView);

        AssertOnWallAtColumn(F(wall).C1, F(wall).XLeft, a, b);
        AssertOnWallAtColumn(F(wall).C2, F(wall).XRight, a, b);

        static void AssertOnWallAtColumn(Vector2 point, int column, Vector2 a, Vector2 b)
        {
            float ray = -1f + (2f * column / Width);
            Vector2 direction = b - a;
            float cross = (direction.X * (point.Y - a.Y)) - (direction.Y * (point.X - a.X));

            Assert.InRange(point.X / point.Y, ray - 1e-4f, ray + 1e-4f);
            Assert.InRange(cross, -1e-2f, 1e-2f);
        }
    }

    [Theory]
    [InlineData(0f, 100, 300)]
    [InlineData(0.25f, 200, 400)]
    public void CalculateWallPlane_FlatSector_ProjectsCeilingAndFloorRows(float yaw, int ceiling, int floor)
    {
        RenderableWall wall = Rotate(WallTestFactory.CreateWall(WallTestFactory.CreateSector(), 0, new Vector2(-64, 256), new Vector2(64, 256)));
        ref WallFrame frame = ref F(wall);

        // eye halfway between the floor at 0 and the ceiling at 128
        Projection().CalculateWallPlane(wall, ref frame, 64f, yaw);

        Assert.Equal((ceiling, floor), (frame.YLeftCeil, frame.YLeftFloor));
        Assert.Equal((ceiling, floor), (frame.YRightCeil, frame.YRightFloor));
    }
}
