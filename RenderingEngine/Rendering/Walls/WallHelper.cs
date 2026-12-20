using SoftwareRendererModels.RenderState;
using System.Numerics;
using System.Runtime.Intrinsics;
using RenderingEngine.Geometry;
using RenderingEngine.Rendering.Memory;
using static RenderingEngine.SharedHelpers;

namespace RenderingEngine.Rendering.Walls;

/// <summary>
/// Calculates and determines which walls can be rendered
/// </summary>
internal sealed class WallHelper
{
    private readonly int _width;
    private readonly int _height;
    private readonly float _scale;
    private readonly float _halfWidth;
    private readonly float _halfHeight;
    private readonly bool[] _visibility;
    private WallEnds[] _ends = new WallEnds[32]; // AI Assisted

    private WallBunch[] _bunches = new WallBunch[32]; // AI Assisted
    private RenderableWall[] _chained = new RenderableWall[32]; // AI Assisted
    private int[] _successors = new int[32]; // AI Assisted
    private bool[] _hasPredecessor = new bool[32]; // AI Assisted
    private RenderableWall[] _visible = new RenderableWall[8];
    private readonly RenderContext _context; // AI Assisted

    public WallHelper(
        int width,
        int height,
        RenderContext context)
    {
        _context = context; // AI Assisted
        this._width = width;
        this._height = height;
        _scale = width * -EngineConstants.HeightToWidthRatio;
        _halfWidth = width / 2f;
        _halfHeight = height / 2f;
        this._visibility = new bool[width];
    }

    public Span<RenderableWall> DetermineWallsToRender(RenderableSector sector, ReadOnlySpan<RenderableWall> portalWallsToOcclude, NeighborsToRender sectorInfo, PlayerFrame player, int frame)
    {
        Span<RenderableWall> rotatedWalls = CalculateRotatedWallsRelativeToPlayer(sector, player, frame);

        rotatedWalls = CullWallsOutsideOfWindow(rotatedWalls, sectorInfo);

        // AI Assisted: a parent wall hides its own copy in the sector it leads into only when both are seen in the same view,
        // or when the parent is the mirror that was just looked through. A mirror seen through an earlier mirror stays.
        for (int i = 0; i < portalWallsToOcclude.Length; i++)
        {
            RenderableWall parent = portalWallsToOcclude[i];

            if (parent.Sector.Definition.MirrorViewId == sector.Definition.MirrorViewId || (i == portalWallsToOcclude.Length - 1 && parent.IsMirror))
            {
                rotatedWalls = FilterParentPortalWall(rotatedWalls, parent);
            }
        }

        if (rotatedWalls.Length <= 1)
        {
            return rotatedWalls;
        }

        Span<WallBunch> bunches = BuildBunches(rotatedWalls);

        return CullWallsBasedOnVisibility(OrderByClosestBunch(bunches, rotatedWalls.Length));
    }

    private Span<RenderableWall> CullWallsOutsideOfWindow(Span<RenderableWall> rotatedWalls, NeighborsToRender sectorInfo)
    {
        // if the horizontal window is smaller than [0..width] (ex, a portal far away)
        // we can cull all walls that won't show up to increase performance significantly

        RenderablePortalWall? renderableWall = sectorInfo.RenderableWall;

        if (renderableWall is null)
        {
            return rotatedWalls;
        }

        int xLeft = renderableWall.XLeft;
        int xRight = renderableWall.XRight;

        int j = 0;
        for (int i = 0; i < rotatedWalls.Length; i++)
        {
            RenderableWall wall = rotatedWalls[i];
            ref WallFrame wallFrame = ref _context.WallFrames.For(wall);

            if (WithinInclusive(wallFrame.XLeft, xLeft, xRight) || WithinInclusive(wallFrame.XRight, xLeft, xRight) || WithinInclusive(xLeft, wallFrame.XLeft, wallFrame.XRight) || WithinInclusive(xRight, wallFrame.XLeft, wallFrame.XRight))
            {
                rotatedWalls[j] = wall;
                j++;
            }
        }

        return rotatedWalls[..j];
    }

    private Span<RenderableWall> CullWallsBasedOnVisibility(Span<RenderableWall> orderedWalls)
    {
        // each wall is visible from XLeft to XRight
        // given a span of sorted walls closest to furthest,
        // we can determine if further away walls can still be rendered

        Span<bool> visibility = this._visibility;
        visibility.Fill(true);

        int j = 0;
        for (int i = 0; i < orderedWalls.Length; i++)
        {
            RenderableWall wall = orderedWalls[i];
            ref WallFrame wallFrame = ref _context.WallFrames.For(wall);
            int xLeft = wallFrame.XLeft;
            int xRight = wallFrame.XRight;

            int xRightExclusive = Math.Min(xRight + 1, _width);
            Span<bool> subspan = visibility[xLeft..xRightExclusive];
            bool visible = subspan.Contains(true);
            
            if (visible)
            {
                subspan.Clear();
                orderedWalls[j] = wall;
                j++;
            }
        }

        return orderedWalls[..j];
    }

    /// <summary>
    /// AI Assisted: rotates each wall of the sector relative to the player, then keeps the walls that are in front of the player and
    /// cross the view. Each wall's frame is looked up once for all of these steps. Order is kept.
    /// </summary>
    public Span<RenderableWall> CalculateRotatedWallsRelativeToPlayer(RenderableSector sector, PlayerFrame player, int frame)
    {
        ReadOnlySpan<RenderableWall> walls = sector.Walls;
        Span<RenderableWall> rotatedWalls = _context.RotatedWallArrayPool.Request(walls.Length);
        int count = 0;

        for (int i = 0; i < walls.Length; i++)
        {
            RenderableWall wall = walls[i];
            ref WallFrame wallFrame = ref _context.WallFrames.For(wall);

            RotateWallIfNeeded(wall, ref wallFrame, frame, player);

            if (IsBehindPlayer(wall, in wallFrame))
            {
                continue;
            }

            CalculateWallPlaneIfNeeded(wall, ref wallFrame, frame, player);

            if (!IsInView(in wallFrame))
            {
                continue;
            }

            rotatedWalls[count] = wall;
            count++;
        }

        return rotatedWalls[..count];
    }

    private static void RotateWallIfNeeded(RenderableWall wall, ref WallFrame wallFrame, int frame, PlayerFrame player)
    {
        if (wallFrame.HasCachedState(frame, WallCacheState.Rotated))
        {
            return;
        }

        wallFrame.R1 = wall.PointA;
        wallFrame.R2 = wall.PointB;

        RotateFrame(ref wallFrame, player.Sin, player.Cos, player.X, player.Y);
        wallFrame.SetCachedState(frame, WallCacheState.Rotated);
    }

    private void CalculateWallPlaneIfNeeded(RenderableWall wall, ref WallFrame wallFrame, int frame, PlayerFrame player)
    {
        if (!wallFrame.HasCachedState(frame, WallCacheState.PlaneCalculated))
        {
            CalculateWallPlane(wall, ref wallFrame, player.Z, player.Yaw);

            wallFrame.SetCachedState(frame, WallCacheState.PlaneCalculated);
        }
    }

    /// <summary>
    /// AI Assisted: In 2.5D Game Engines, walls are culled when both points are behind the player, both points are beside the render cone,
    /// or the wall faces away from the player. See https://theforceengine.github.io/2020/05/16/DFRender1.html
    /// </summary>
    private static bool IsBehindPlayer(RenderableWall wall, in WallFrame wallFrame)
    {
        (float x1, float y1) = wallFrame.R1;
        (float x2, float y2) = wallFrame.R2;

        if (y1 <= 0f && y2 <= 0f)
        {
            return true;
        }

        if ((x1 < -y1 && x2 < -y2) || (x1 > y1 && x2 > y2))
        {
            return true;
        }

        return !wall.TwoSided && x2 * y1 < y2 * x1;
    }

    private static bool IsInView(in WallFrame wallFrame)
    {
        return wallFrame.IntersectsView && wallFrame.YLeftFloor >= wallFrame.YLeftCeil;
    }

    /// <summary>
    /// AI Assisted: stores, on every portal wall of <paramref name="sector"/> that touches a slope, the neighbor's slope
    /// reference line in the space this sector renders in
    /// The slope math reads these copies instead of the neighbor's own rotated walls.
    /// </summary>
    public void CalculateNeighborSlopeReferences(PlayerFrame player,
        ReadOnlySpan<RenderableSector> sectors,
        RenderableSector sector)
    {
        float pSin = player.Sin;
        float pCos = player.Cos;
        float px = player.X;
        float py = player.Y;

        bool sectorIsSloped = sector.Settings.Sloped;

        for (int i = 0; i < sector.Walls.Length; i++)
        {
            RenderableWall wall = sector.Walls[i];
            ref WallFrame wallFrame = ref _context.WallFrames.For(wall);

            if (!wall.IsPortal || wall.Neighbor == sector.Id)
            {
                continue;
            }

            RenderableSector n = sectors[wall.Neighbor!.Value];

            if (!sectorIsSloped && !n.Settings.Sloped)
            {
                continue;
            }

            RenderableWall reference = n.Walls[0];
            wallFrame.NeighborSlopeRef1 = Geometry2D.RotateVertex(reference.PointA, pSin, pCos, px, py);
            wallFrame.NeighborSlopeRef2 = Geometry2D.RotateVertex(reference.PointB, pSin, pCos, px, py);
        }
    }

    private static Span<RenderableWall> FilterParentPortalWall(Span<RenderableWall> rotatedWalls, RenderableWall parentSectorWall)
    {
        for (int i = 0; i < rotatedWalls.Length; i++)
        {
            RenderableWall wall = rotatedWalls[i];

            if (wall.Id == parentSectorWall.Id)
            {
                for (int j = i + 1; j < rotatedWalls.Length; j++, i++)
                {
                    rotatedWalls[i] = rotatedWalls[j];
                }

                rotatedWalls = rotatedWalls[..i];
                return rotatedWalls;
            }
        }

        return rotatedWalls;
    }

    /// <summary>
    /// AI Assisted: a bunch is a chain of walls joined end to start that only advances left to right on screen,
    /// so its walls can never hide each other. Walls are stored contiguously per bunch in <see cref="_chained"/>.
    /// </summary>
    private Span<WallBunch> BuildBunches(ReadOnlySpan<RenderableWall> walls)
    {
        int count = walls.Length;

        if (_chained.Length < count)
        {
            int capacity = (int)BitOperations.RoundUpToPowerOf2((uint)count);
            _bunches = new WallBunch[capacity];
            _chained = new RenderableWall[capacity];
            _ends = new WallEnds[capacity];
            _successors = new int[capacity];
            _hasPredecessor = new bool[capacity];
        }

        Span<WallEnds> ends = _ends.AsSpan(0, count);
        for (int i = 0; i < count; i++)
        {
            ends[i] = new WallEnds(in _context.WallFrames.For(walls[i]));
        }

        Span<int> successors = _successors.AsSpan(0, count);
        Span<bool> hasPredecessor = _hasPredecessor.AsSpan(0, count);
        successors.Fill(-1);
        hasPredecessor.Clear();

        // sector walls are not guaranteed to be in loop order, so search for each successor
        for (int i = 0; i < count; i++)
        {
            ref readonly WallEnds wall = ref ends[i];

            for (int n = 0; n < count; n++)
            {
                ref readonly WallEnds next = ref ends[n];

                if (n != i && !hasPredecessor[n] && Vector2.DistanceSquared(wall.R2, next.R1) < 1e-6f && // AI Assisted: tolerance for mirrored copies
                     next.XLeft > wall.XRight)
                {
                    successors[i] = n;
                    hasPredecessor[n] = true;
                    break;
                }
            }
        }

        int bunchCount = 0;
        int length = 0;

        for (int i = 0; i < count; i++)
        {
            if (hasPredecessor[i])
            {
                continue;
            }

            int start = length;
            int last = i;

            for (int w = i; w >= 0; w = successors[w])
            {
                _chained[length++] = walls[w];
                last = w;
            }

            _bunches[bunchCount++] = new WallBunch(start, length - start, ends[i].XLeft, ends[last].XRight);
        }

        // XLeft never decreases along a chain and a cycle would need it to, except for zero width walls
        for (int i = 0; length < count && i < count; i++)
        {
            if (_chained.AsSpan(0, length).Contains(walls[i]))
            {
                continue;
            }

            _chained[length] = walls[i];
            _bunches[bunchCount++] = new WallBunch(length++, 1, ends[i].XLeft, ends[i].XRight);
        }

        return _bunches.AsSpan(0, bunchCount);
    }

    // AI Assisted
    private Span<RenderableWall> OrderByClosestBunch(Span<WallBunch> bunches, int wallCount)
    {
        if (_visible.Length < wallCount)
        {
            Array.Resize(ref _visible, wallCount);
        }

        int length = 0;

        while (!bunches.IsEmpty)
        {
            int closest = FindClosestBunch(bunches);
            WallBunch bunch = bunches[closest];

            _chained.AsSpan(bunch.Start, bunch.Count).CopyTo(_visible.AsSpan(length));
            length += bunch.Count;

            bunches[closest] = bunches[^1];
            bunches = bunches[..^1];
        }

        return _visible.AsSpan(0, length);
    }

    /// <summary>
    /// AI Assisted: Build's selection pass. "In front of" is only a partial order, so bunches that could not be
    /// compared with the current best are revisited whenever the best changes.
    /// </summary>
    private int FindClosestBunch(Span<WallBunch> bunches)
    {
        int closest = 0;
        bunches[0].Compared = true;

        for (int i = 1; i < bunches.Length; i++)
        {
            int order = CompareBunches(bunches[i], bunches[closest]);
            bunches[i].Compared = order != 0;

            if (order < 0)
            {
                closest = i;
            }
        }

        for (int i = 0; i < bunches.Length; i++)
        {
            if (bunches[i].Compared)
            {
                continue;
            }

            int order = CompareBunches(bunches[i], bunches[closest]);

            if (order == 0)
            {
                continue;
            }

            bunches[i].Compared = true;

            if (order < 0)
            {
                closest = i;
                i = -1;
            }
        }

        return closest;
    }

    // AI Assisted: negative when a is in front, positive when b is in front, zero when undecided
    private int CompareBunches(in WallBunch a, in WallBunch b)
    {
        if (a.XRight < b.XLeft || b.XRight < a.XLeft)
        {
            return 0;
        }

        return a.XLeft >= b.XLeft ?
            WallComparer.Compare(_chained[a.Start], FindWallAtColumn(b, a.XLeft), _context.WallFrames) :
            WallComparer.Compare(FindWallAtColumn(a, b.XLeft), _chained[b.Start], _context.WallFrames);
    }

    // AI Assisted
    private RenderableWall FindWallAtColumn(in WallBunch bunch, int x)
    {
        int last = bunch.Start + bunch.Count - 1;
        int i = bunch.Start;

        while (i < last && _context.WallFrames.For(_chained[i]).XRight < x)
        {
            i++;
        }

        return _chained[i];
    }

    public void CalculateWallPlane(RenderableWall wall, ref WallFrame wallFrame, float pz, float yaw)
    {
        // calculate the x, y for the wall on the screen for both points
        float rx1 = wallFrame.R1.X;
        float ry1 = wallFrame.R1.Y;
        float rx2 = wallFrame.R2.X;
        float ry2 = wallFrame.R2.Y;

        Vector2 xProjV = new Vector2(_halfWidth) - new Vector2(rx1, rx2) / new Vector2(ry1, ry2) * _scale; // AI Assisted
        float xLeft = xProjV.X;
        float xRight = xProjV.Y;

        wallFrame.IntersectsView = false;

        // part of the wall is in the back
        if (ry1 <= 0f || ry2 <= 0f)
        {
            float d2x = rx2 - rx1;
            float d2y = ry2 - ry1;

            bool intersectsL = SlopeMath.TryGetSegmentIntersectionZero2(-EngineConstants.CameraPlaneX, rx1, ry1, d2x, d2y,
                out float xDistanceL, out float yDistanceL);

            bool intersectsR = SlopeMath.TryGetSegmentIntersectionZero2(EngineConstants.CameraPlaneX, rx2, ry2, -d2x, -d2y,
                out float xDistanceR, out float yDistanceR);

            if (intersectsL && intersectsR)
            {
                rx1 = xDistanceL;
                ry1 = yDistanceL;

                rx2 = xDistanceR;
                ry2 = yDistanceR;

                xLeft = 0;
                xRight = _width - 1;

                wallFrame.IntersectsView = true;
                // wall.Flipped = true;
            }
            else if (intersectsL || intersectsR)
            {
                float xDistance = intersectsL ? xDistanceL : xDistanceR;
                float yDistance = intersectsL ? yDistanceL : yDistanceR;

                if (ry1 <= 0f)
                {
                    rx1 = xDistance;
                    ry1 = yDistance;
                    xLeft = _halfWidth - rx1 / ry1 * _scale;
                }
                else
                {
                    rx2 = xDistance;
                    ry2 = yDistance;
                    xRight = _halfWidth - rx2 / ry2 * _scale;
                }

                //wall.Flipped = true;
            }
            else
            {
                // despite one the wall going behind the player's view
                // player's view doesn't intersect at corners
                // we assume wall can't be drawn
                wallFrame.IntersectsView = false;
                return;
            }
        }

        Clamp(ref xLeft, ref xRight);

        if (xLeft >= xRight)
        {
            wallFrame.IntersectsView = false;
            return;
        }

        // AI Assisted: a wall owns the columns whose ray crosses it (xLeft <= column < xRight),
        // so walls that share a vertex never claim the same column
        int xLeftInt = float.ConvertToIntegerNative<int>(MathF.Ceiling(xLeft));
        int xRightInt = xRight >= _width - 1f ? _width - 1 : float.ConvertToIntegerNative<int>(MathF.Ceiling(xRight)) - 1;

        if (xRightInt < xLeftInt)
        {
            wallFrame.IntersectsView = false;
            return;
        }

        wallFrame.IntersectsView = true;
        WallProjection.ProjectEndpointsToColumns(_width, xLeftInt, xRightInt, ref rx1, ref ry1, ref rx2, ref ry2);

        wallFrame.C1 = new(rx1, ry1);
        wallFrame.C2 = new(rx2, ry2);
        wallFrame.AvgDepth = (ry1 + ry2) * 0.5f; // AI Assisted

        wallFrame.XLeft = xLeftInt;
        wallFrame.XRight = xRightInt;

        float sectorCeil = wall.Sector.Ceiling - pz;
        float sectorFloor = wall.Sector.Floor - pz;

        // AI Assisted: pack (ceil/ry1, floor/ry1, ceil/ry2, floor/ry2) into one SIMD divide
        Vector4 denomV = new(ry1, ry1, ry2, ry2);
        Vector4 halfHeightV = new(_halfHeight);
        Vector4 heightV = new(_height);
        Vector4 yawV = new(yaw);

        Vector4 flatNumeratorV = new(sectorCeil, sectorFloor, sectorCeil, sectorFloor);
        Vector4 flatPlaneV = halfHeightV - (flatNumeratorV / denomV - yawV) * heightV; // AI Assisted

        Vector128<int> xyzwV = Vector128.ConvertToInt32Native(flatPlaneV.AsVector128());

        wallFrame.YLeftCeil = xyzwV[0];
        wallFrame.YLeftFloor = xyzwV[1];
        wallFrame.YRightCeil = xyzwV[2];
        wallFrame.YRightFloor = xyzwV[3];

        // a sector with no floor/ceiling slope produces a sloped plane identical to the flat one. AI Assisted
        bool sectorSloped = wall.Sector.FloorSlope.HasValue || wall.Sector.CeilingSlope.HasValue;

        if (sectorSloped)
        {
            (float yFloorA, float yCeilA, float yFloorB, float yCeilB) = SlopeMath.CalculateSlopedFloorCeiling(wall.Sector, wall, _context.WallFrames);

            Vector4 slopedNumeratorV = new(yCeilA - pz, yFloorA - pz, yCeilB - pz, yFloorB - pz);
            Vector4 slopedPlaneV = halfHeightV - (slopedNumeratorV / denomV - yawV) * heightV; // AI Assisted

            xyzwV = Vector128.ConvertToInt32Native(slopedPlaneV.AsVector128());

            wallFrame.YLeftCeilSloped = xyzwV[0];
            wallFrame.YLeftFloorSloped = xyzwV[1];
            wallFrame.YRightCeilSloped = xyzwV[2];
            wallFrame.YRightFloorSloped = xyzwV[3];
        }
        else
        {
            wallFrame.YLeftCeilSloped = wallFrame.YLeftCeil;
            wallFrame.YLeftFloorSloped = wallFrame.YLeftFloor;
            wallFrame.YRightCeilSloped = wallFrame.YRightCeil;
            wallFrame.YRightFloorSloped = wallFrame.YRightFloor;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void Clamp(ref float xLeft, ref float xRight)
        {
            xLeft = Math.Clamp(xLeft, 0f, _width - 1f);
            xRight = Math.Clamp(xRight, 0f, _width - 1f);
        }
    }

    public RenderableWall RotateWall(RenderableWall wall, float psin, float pcos, float px, float py)
    {
        ref WallFrame wallFrame = ref _context.WallFrames.For(wall);
        Debug.Assert(wallFrame.R1 == wall.PointA);
        Debug.Assert(wallFrame.R2 == wall.PointB);

        RotateFrame(ref wallFrame, psin, pcos, px, py);

        return wall;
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

    // AI Assisted: the frame values the bunch search reads, copied once per call
    private readonly struct WallEnds
    {
        public readonly Vector2 R1;
        public readonly Vector2 R2;
        public readonly int XLeft;
        public readonly int XRight;

        public WallEnds(in WallFrame frame)
        {
            R1 = frame.R1;
            R2 = frame.R2;
            XLeft = frame.XLeft;
            XRight = frame.XRight;
        }
    }

    // AI Assisted
    private struct WallBunch
    {
        public readonly int Start;
        public readonly int Count;
        public readonly int XLeft;
        public readonly int XRight;
        public bool Compared;

        public WallBunch(int start, int count, int xLeft, int xRight)
        {
            Start = start;
            Count = count;
            XLeft = xLeft;
            XRight = xRight;
            Compared = false;
        }
    }
}
