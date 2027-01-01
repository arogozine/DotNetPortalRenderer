using RenderingEngine.Snapshot;
using SoftwareRendererModels.Map;
using SoftwareRendererModels.Geometry;
using System.Numerics;
using RenderingEngine.Rendering.Memory;
using Tooling;

namespace RenderingEngine.Rendering.Walls;

// AI Assisted
/// <summary>
/// determines which walls of a sector can be seen, closest first
/// </summary>
internal sealed class WallSelector
{
    private readonly WallFrameBuffer _frames;
    private readonly WallPlaneProjection _projection;
    private readonly WallCuller _culler;
    private readonly WallOrdering _ordering;
    private readonly QuickArrayPool<MapWall> _rotatedWalls = new();  // reused from one frame to the next

    public WallSelector(FrameResources resources)
    {
        _frames = resources.WallFrames;
        _projection = new WallPlaneProjection(resources.PixelWidth, resources.PixelHeight, _frames);
        _culler = new WallCuller(resources.PixelWidth, resources.Strip, _frames);
        _ordering = new WallOrdering(_frames);
    }

    // the walls it returned are not valid afterwards
    public void ResetFrame() => _rotatedWalls.ClearAndOptimize();

    public Span<MapWall> DetermineWallsToRender(in FrameContext frame, MapSector sector,
        scoped ReadOnlySpan<MapWall> portalWallsToOcclude, NeighborsToRender sectorInfo)
    {
        Span<MapWall> rotatedWalls = CalculateRotatedWallsRelativeToPlayer(in frame, sector);

        rotatedWalls = _culler.CullWallsOutsideOfWindow(rotatedWalls, sectorInfo);

        // a parent wall hides its own copy in the sector it leads into only when both are seen in the same view,
        // or when the parent is the mirror that was just looked through. A mirror seen through an earlier mirror stays.
        int viewId = frame.Sectors.ViewIdOf(sector);

        for (int i = 0; i < portalWallsToOcclude.Length; i++)
        {
            MapWall parent = portalWallsToOcclude[i];

            if (frame.Sectors.ViewIdOf(parent.Sector) == viewId || (i == portalWallsToOcclude.Length - 1 && parent.IsMirror))
            {
                rotatedWalls = WallCuller.FilterParentPortalWall(rotatedWalls, parent);
            }
        }

        if (rotatedWalls.Length <= 1)
        {
            return rotatedWalls;
        }

        return _culler.CullWallsBasedOnVisibility(_ordering.OrderFrontToBack(rotatedWalls));
    }

    /// <summary>
    /// rotates each wall of the sector relative to the player, then keeps the walls that are in front of the player and
    /// cross the view. Each wall's frame is looked up once for all of these steps. Order is kept.
    /// </summary>
    public Span<MapWall> CalculateRotatedWallsRelativeToPlayer(in FrameContext frame, MapSector sector)
    {
        ReadOnlySpan<MapWall> walls = sector.Walls;
        ref readonly SectorState state = ref frame.Sectors.StateOf(sector);
        Span<MapWall> rotatedWalls = _rotatedWalls.Request(walls.Length);
        int count = 0;

        for (int i = 0; i < walls.Length; i++)
        {
            MapWall wall = walls[i];
            ref WallFrame wallFrame = ref _frames.For(wall);

            RotateWallIfNeeded(wall, ref wallFrame, frame.Frame, in frame.Eye);

            if (WallCuller.IsBehindPlayer(wall, in wallFrame))
            {
                continue;
            }

            CalculateWallPlaneIfNeeded(wall, in state, ref wallFrame, frame.Frame, in frame.Eye);

            if (!WallCuller.IsInView(in wallFrame))
            {
                continue;
            }

            rotatedWalls[count] = wall;
            count++;
        }

        return rotatedWalls[..count];
    }

    private static void RotateWallIfNeeded(MapWall wall, ref WallFrame wallFrame, int frame, in Eye eye)
    {
        if (wallFrame.HasCachedState(frame, WallCacheState.Rotated))
        {
            return;
        }

        wallFrame.R1 = wall.PointA;
        wallFrame.R2 = wall.PointB;

        RotateFrame(ref wallFrame, eye.Sin, eye.Cos, eye.X, eye.Y);
        wallFrame.SetCachedState(frame, WallCacheState.Rotated);
    }

    private void CalculateWallPlaneIfNeeded(MapWall wall, in SectorState sector, ref WallFrame wallFrame, int frame, in Eye eye)
    {
        if (!wallFrame.HasCachedState(frame, WallCacheState.PlaneCalculated))
        {
            _projection.CalculateWallPlane(wall, in sector, ref wallFrame, eye.Z, eye.Yaw);

            wallFrame.SetCachedState(frame, WallCacheState.PlaneCalculated);
        }
    }

    /// <summary>
    /// stores, on every portal wall of <paramref name="sector"/> that touches a slope, the neighbor's slope
    /// reference line in the space this sector renders in
    /// The slope math reads these copies instead of the neighbor's own rotated walls.
    /// </summary>
    public void CalculateNeighborSlopeReferences(in FrameContext frame, MapSector sector)
    {
        float pSin = frame.Eye.Sin;
        float pCos = frame.Eye.Cos;
        float px = frame.Eye.X;
        float py = frame.Eye.Y;

        bool sectorIsSloped = frame.Sectors.StateOf(sector).Settings.Sloped;

        for (int i = 0; i < sector.Walls.Length; i++)
        {
            MapWall wall = sector.Walls[i];
            ref WallFrame wallFrame = ref _frames.For(wall);

            if (!wall.IsPortal || wall.Neighbor == sector.Id)
            {
                continue;
            }

            MapSector n = frame.Sectors[wall.Neighbor!.Value];

            if (!sectorIsSloped && !frame.Sectors.StateOf(n).Settings.Sloped)
            {
                continue;
            }

            MapWall reference = n.Walls[0];
            wallFrame.NeighborSlopeRef1 = Geometry2D.RotateVertex(reference.PointA, pSin, pCos, px, py);
            wallFrame.NeighborSlopeRef2 = Geometry2D.RotateVertex(reference.PointB, pSin, pCos, px, py);
        }
    }

    private static void RotateFrame(ref WallFrame wallFrame, float psin, float pcos, float px, float py)
    {
        Vector2 p1 = wallFrame.R1;
        Vector2 p2 = wallFrame.R2;

        wallFrame.Length = Vector2.Distance(p1, p2);

        // rotate vertex points to face 'up' from player at (0, 0)
        wallFrame.R1 = Geometry2D.RotateVertex(p1, psin, pcos, px, py);
        wallFrame.R2 = Geometry2D.RotateVertex(p2, psin, pcos, px, py);
    }
}
