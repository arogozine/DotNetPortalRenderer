using RenderingEngine.Snapshot;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Walls;

namespace Tests.RenderingEngine.Rendering.Walls;

// AI Assisted
public class WallCullerTests
{
    // faces +Y, so a point is (side, depth)
    private static readonly Eye Player = new() { Sin = 1f, Cos = 0f, X = 0f, Y = 0f, Z = 0f };

    private static RenderableSector Sector(params (Vector2 A, Vector2 B, int? SectorTo)[] walls)
    {
        RenderableSector sector = WallTestFactory.CreateSector(wallCount: walls.Length);

        for (int i = 0; i < walls.Length; i++)
        {
            _ = WallTestFactory.AddWall(sector, i, walls[i].A, walls[i].B, walls[i].SectorTo);
        }

        return sector;
    }

    private static int[] Visible(RenderableSector sector, NeighborsToRender? entry = null)
    {
        if (entry is null)
        {
            entry = new NeighborsToRender();
            entry.Initialize(sector);
        }

        return WallTestFactory.CreateHelper(new WallFrameBuffer())
            .DetermineWallsToRender(RenderTestHelpers.FrameOf(Player), sector, [], entry)
            .ToArray().Select(w => w.Id).Order().ToArray();
    }

    [Fact]
    public void DetermineWallsToRender_WallBehindThePlayer_IsCulled()
    {
        Assert.Empty(Visible(Sector((new(1, -10), new(-1, -10), null))));
    }

    [Theory]
    [InlineData(-30, -20)]
    [InlineData(20, 30)]
    public void DetermineWallsToRender_WallBesideTheViewCone_IsCulled(float fromSide, float toSide)
    {
        Assert.Empty(Visible(Sector((new(fromSide, 10), new(toSide, 10), null))));
    }

    [Fact]
    public void DetermineWallsToRender_SolidWallFacingAway_IsCulled()
    {
        Assert.Empty(Visible(Sector((new(1, 10), new(-1, 10), null))));
    }

    [Fact]
    public void DetermineWallsToRender_PortalWallFacingAway_IsNotBackfaceCulled()
    {
        // a two sided wall skips the facing test, but its ends still have to run left to right on screen
        Assert.Equal([0], Visible(Sector((new(-1, 10), new(1, 10), 1))));
    }

    [Fact]
    public void DetermineWallsToRender_WallHiddenByANearerWall_IsCulled()
    {
        Assert.Equal([0], Visible(Sector((new(-4, 5), new(4, 5), null), (new(-2, 10), new(2, 10), null))));
    }

    [Fact]
    public void DetermineWallsToRender_WallPartlyHidden_IsKept()
    {
        Assert.Equal([0, 1], Visible(Sector((new(-2, 5), new(2, 5), null), (new(-20, 20), new(20, 20), null))));
    }

    [Fact]
    public void DetermineWallsToRender_WallOutsideThePortalWindow_IsCulled()
    {
        // the walls cover columns 64 to 127 and 512 to 575
        RenderableSector sector = Sector((new(-8, 10), new(-6, 10), null), (new(6, 10), new(8, 10), null));
        var window = new RenderablePortalWall();
        window.Initialize(sector.Walls[0], 0, 300, 0, default);
        var entry = new NeighborsToRender();
        entry.Initialize(ArraySegment<RenderableWall>.Empty, window, sector);

        Assert.Equal([0], Visible(sector, entry));
    }
}
