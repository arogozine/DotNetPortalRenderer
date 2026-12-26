using RenderingEngine.Snapshot;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.Geometry;
using SoftwareRendererModels.RenderState;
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
    private readonly QuickArrayPool<RenderableWall> _rotatedWalls = new();  // reused from one frame to the next

    public WallSelector(FrameResources resources)
    {
        _frames = resources.WallFrames;
        _projection = new WallPlaneProjection(resources.PixelWidth, resources.PixelHeight, _frames);
        _culler = new WallCuller(resources.PixelWidth, _frames);
        _ordering = new WallOrdering(_frames);
    }

    // the walls it returned are not valid afterwards
    public void ResetFrame() => _rotatedWalls.ClearAndOptimize();

    public Span<RenderableWall> DetermineWallsToRender(in FrameContext frame, RenderableSector sector,
        ReadOnlySpan<RenderableWall> portalWallsToOcclude, NeighborsToRender sectorInfo)
    {
        Span<RenderableWall> rotatedWalls = CalculateRotatedWallsRelativeToPlayer(in frame, sector);

        rotatedWalls = _culler.CullWallsOutsideOfWindow(rotatedWalls, sectorInfo);

        // a parent wall hides its own copy in the sector it leads into only when both are seen in the same view,
        // or when the parent is the mirror that was just looked through. A mirror seen through an earlier mirror stays.
        for (int i = 0; i < portalWallsToOcclude.Length; i++)
        {
            RenderableWall parent = portalWallsToOcclude[i];

            if (parent.Sector.Definition.MirrorViewId == sector.Definition.MirrorViewId || (i == portalWallsToOcclude.Length - 1 && parent.IsMirror))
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
    public Span<RenderableWall> CalculateRotatedWallsRelativeToPlayer(in FrameContext frame, RenderableSector sector)
    {
        ReadOnlySpan<RenderableWall> walls = sector.Walls;
        Span<RenderableWall> rotatedWalls = _rotatedWalls.Request(walls.Length);
        int count = 0;

        for (int i = 0; i < walls.Length; i++)
        {
            RenderableWall wall = walls[i];
            ref WallFrame wallFrame = ref _frames.For(wall);

            RotateWallIfNeeded(wall, ref wallFrame, frame.Frame, in frame.Eye);

            if (WallCuller.IsBehindPlayer(wall, in wallFrame))
            {
                continue;
            }

            CalculateWallPlaneIfNeeded(wall, ref wallFrame, frame.Frame, in frame.Eye);

            if (!WallCuller.IsInView(in wallFrame))
            {
                continue;
            }

            rotatedWalls[count] = wall;
            count++;
        }

        return rotatedWalls[..count];
    }

    private static void RotateWallIfNeeded(RenderableWall wall, ref WallFrame wallFrame, int frame, in Eye eye)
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

    private void CalculateWallPlaneIfNeeded(RenderableWall wall, ref WallFrame wallFrame, int frame, in Eye eye)
    {
        if (!wallFrame.HasCachedState(frame, WallCacheState.PlaneCalculated))
        {
            _projection.CalculateWallPlane(wall, ref wallFrame, eye.Z, eye.Yaw);

            wallFrame.SetCachedState(frame, WallCacheState.PlaneCalculated);
        }
    }

    /// <summary>
    /// stores, on every portal wall of <paramref name="sector"/> that touches a slope, the neighbor's slope
    /// reference line in the space this sector renders in
    /// The slope math reads these copies instead of the neighbor's own rotated walls.
    /// </summary>
    public void CalculateNeighborSlopeReferences(in FrameContext frame, RenderableSector sector)
    {
        float pSin = frame.Eye.Sin;
        float pCos = frame.Eye.Cos;
        float px = frame.Eye.X;
        float py = frame.Eye.Y;

        bool sectorIsSloped = sector.Settings.Sloped;

        for (int i = 0; i < sector.Walls.Length; i++)
        {
            RenderableWall wall = sector.Walls[i];
            ref WallFrame wallFrame = ref _frames.For(wall);

            if (!wall.IsPortal || wall.Neighbor == sector.Id)
            {
                continue;
            }

            RenderableSector n = frame.Sectors[wall.Neighbor!.Value];

            if (!sectorIsSloped && !n.Settings.Sloped)
            {
                continue;
            }

            RenderableWall reference = n.Walls[0];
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
