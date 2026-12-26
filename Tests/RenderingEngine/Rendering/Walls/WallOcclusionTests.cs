using RenderingEngine.Snapshot;
using SoftwareRendererModels.Map;
using System.Numerics;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering;

namespace Tests.RenderingEngine.Rendering.Walls;

// AI Assisted
public class WallOcclusionTests
{
    private const int ParentWallId = 1;

    // faces +Y, so world and rotated coordinates are identical
    private static readonly Eye Player = new() { Sin = 1f, Cos = 0f, X = 0f, Y = 0f, Z = 0f };

    private static int[] Visible(int sectorViewId, params (MapWall Wall, int ViewId)[] parents)
    {
        MapSector sector = WallTestFactory.CreateSector(5,
            WallTestFactory.CreateIndexedWall(0, new Vector2(-3, 10), new Vector2(-1, 10)),
            WallTestFactory.CreateIndexedWall(ParentWallId, new Vector2(1, 10), new Vector2(3, 10)));
        SectorTable sectors = TestSectors.TableOfViews([(sector, sectorViewId), .. parents.Select(static p => (p.Wall.Sector, p.ViewId))]);

        var entry = new NeighborsToRender();
        entry.Initialize(sector);

        return WallTestFactory.CreateHelper(new WallFrameBuffer())
            .DetermineWallsToRender(RenderTestHelpers.FrameOf(Player, sectors), sector, parents.Select(static p => p.Wall).ToArray(), entry)
            .ToArray().Select(w => w.Id).Order().ToArray();
    }

    private static (MapWall Wall, int ViewId) Parent(int sectorViewId, bool mirror) =>
        (Portal(9, ParentWallId, mirror), sectorViewId);

    // into the sector under test
    private static MapWall Portal(int fromSector, int id, bool mirror = false) =>
        WallTestFactory.CreateSector(fromSector, WallTestFactory.CreateWall(id, new Vector2(1, 5), new Vector2(3, 5), sectorTo: 5, mirror: mirror)).Walls[0];

    [Fact]
    public void DetermineWallsToRender_ParentInTheSameView_HidesItsOwnCopy()
    {
        Assert.Equal([0], Visible(sectorViewId: 0, Parent(sectorViewId: 0, mirror: false)));
    }

    [Fact]
    public void DetermineWallsToRender_ParentInTheSameMirroredView_HidesItsOwnCopy()
    {
        Assert.Equal([0], Visible(sectorViewId: 2, Parent(sectorViewId: 2, mirror: false)));
    }

    [Fact]
    public void DetermineWallsToRender_PortalParentFromAnotherView_KeepsTheWall()
    {
        Assert.Equal([0, ParentWallId], Visible(sectorViewId: 2, Parent(sectorViewId: 0, mirror: false)));
    }

    [Fact]
    public void DetermineWallsToRender_MirrorJustLookedThrough_HidesItsOwnCopy()
    {
        Assert.Equal([0], Visible(sectorViewId: 2, Parent(sectorViewId: 0, mirror: true)));
    }

    [Fact]
    public void DetermineWallsToRender_MirrorSeenThroughAnEarlierMirror_KeepsTheWall()
    {
        (MapWall, int) earlierMirror = Parent(sectorViewId: 0, mirror: true);
        (MapWall, int) lastPortal = (Portal(8, 77), 0);

        Assert.Equal([0, ParentWallId], Visible(sectorViewId: 2, earlierMirror, lastPortal));
    }
}
