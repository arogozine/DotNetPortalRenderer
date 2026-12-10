using RenderingEngine.Tooling;
using SoftwareRendererModels;
using System.Numerics;
using System.Runtime.Intrinsics;
using static RenderingEngine.Engine.SharedHelpers;

namespace RenderingEngine.Engine
{
    /// <summary>
    /// Calculates and determines which walls can be rendered
    /// </summary>
    internal sealed class WallHelper
    {
        private readonly int width;
        private readonly int height;
        private readonly float _scale;
        private readonly float _halfWidth;
        private readonly float _halfHeight;
        private readonly bool[] visibility;

        private WallBunch[] _bunches = new WallBunch[32]; // AI Assisted
        private RenderableWall[] _chained = new RenderableWall[32]; // AI Assisted
        private int[] _successors = new int[32]; // AI Assisted
        private bool[] _hasPredecessor = new bool[32]; // AI Assisted
        private RenderableWall[] _visible = new RenderableWall[8];

        public WallHelper(
            int width,
            int height)
        {
            this.width = width;
            this.height = height;
            _scale = width * -EngineConstants.HeightToWidthRatio;
            _halfWidth = width / 2f;
            _halfHeight = height / 2f;
            this.visibility = new bool[width];
        }

        public Span<RenderableWall> DetermineWallsToRender(RenderableSector sector, ReadOnlySpan<RenderableWall> portalWallsToOcclude, NeighborsToRender sectorInfo, PortalPlayerSnapshot player, int frame)
        {
            Span<RenderableWall> rotatedWalls = CalculateRotatedWallsRelativeToPlayer(sector, player, frame);

            rotatedWalls = CullWallsOutsideOfWindow(rotatedWalls, sectorInfo);

            // AI Assisted: a parent wall hides its own copy in the sector it leads into only when both are seen in the same view,
            // or when the parent is the mirror that was just looked through. A mirror seen through an earlier mirror stays.
            for (int i = 0; i < portalWallsToOcclude.Length; i++)
            {
                RenderableWall parent = portalWallsToOcclude[i];

                if (parent.Sector.MapSector.MirrorViewId == sector.MapSector.MirrorViewId || (i == portalWallsToOcclude.Length - 1 && parent.IsMirror))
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

        private static Span<RenderableWall> CullWallsOutsideOfWindow(Span<RenderableWall> rotatedWalls, NeighborsToRender sectorInfo)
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

                if (WithinInclusive(wall.XLeft, xLeft, xRight) || WithinInclusive(wall.XRight, xLeft, xRight) || WithinInclusive(xLeft, wall.XLeft, wall.XRight) || WithinInclusive(xRight, wall.XLeft, wall.XRight))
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

            Span<bool> visibility = this.visibility;
            visibility.Fill(true);

            int j = 0;
            for (int i = 0; i < orderedWalls.Length; i++)
            {
                RenderableWall wall = orderedWalls[i];
                int xLeft = wall.XLeft;
                int xRight = wall.XRight;

                int xRightExclusive = Math.Min(xRight + 1, width);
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

        public Span<RenderableWall> CalculateRotatedWallsRelativeToPlayer(RenderableSector sector, PortalPlayerSnapshot player, int frame)
        {
            Span<RenderableWall> rotatedWalls = RotateSectorWallsRelativeToPlayer(sector, player, frame);

            rotatedWalls = FilterOutWallsBehindPlayer(rotatedWalls);
            CalculateWallPlanes(rotatedWalls, player, frame);
            rotatedWalls = FilterOutWallsOutsideView(rotatedWalls);

            return rotatedWalls;
        }

        public static Span<RenderableWall> RotateSectorWallsRelativeToPlayer(RenderableSector sector, PortalPlayerSnapshot player, int frame)
        {
            ReadOnlySpan<RenderableWall> walls = sector.Walls;
            Span<RenderableWall> rotatedWalls = ObjectPool.RotatedWallArrayPool.Request(walls.Length);

            Debug.Assert(rotatedWalls.Length == walls.Length);

            float pSin = player.Sin;
            float pCos = player.Cos;
            float px = player.X;
            float py = player.Y;

            // Rotate relative to player
            for (int i = 0; i < walls.Length; i++)
            {
                RenderableWall wall = walls[i];

                RotateWallIfNeeded(wall, frame, pSin, pCos, px, py);
                rotatedWalls[i] = wall;
            }

            return rotatedWalls;
        }

        /// <summary>
        /// Rotates every wall of <paramref name="sector"/> relative to the player, without allocating
        /// the pooled rotated-wall array <see cref="RotateSectorWallsRelativeToPlayer"/> returns.
        /// Used by the single-threaded pre-pass in PortalRenderer so per-wall rotation is already cached
        /// (see <see cref="RenderableWall.HasCachedState"/>) by the time the parallel per-sector work runs.
        /// </summary>
        public static void PreRotateSectorWalls(RenderableSector sector, PortalPlayerSnapshot player, int frame)
        {
            ReadOnlySpan<RenderableWall> walls = sector.Walls;

            float pSin = player.Sin;
            float pCos = player.Cos;
            float px = player.X;
            float py = player.Y;

            for (int i = 0; i < walls.Length; i++)
            {
                RotateWallIfNeeded(walls[i], frame, pSin, pCos, px, py);
            }
        }

        private static void RotateWallIfNeeded(RenderableWall wallToRotate, int frame, float pSin, float pCos, float px, float py)
        {
            if (wallToRotate.HasCachedState(frame, WallCacheState.Rotated))
            {
                return;
            }

            wallToRotate.R1 = wallToRotate.PointA;
            wallToRotate.R2 = wallToRotate.PointB;

            _ = RotateWall(wallToRotate, pSin, pCos, px, py);
            wallToRotate.SetCachedState(frame, WallCacheState.Rotated);
        }

        /// <summary>
        /// AI Assisted: stores, on every portal wall of <paramref name="sector"/> that touches a slope, the neighbor's slope
        /// reference line in the space this sector renders in
        /// The slope math reads these copies instead of the neighbor's own rotated walls.
        /// </summary>
        public static void CalculateNeighborSlopeReferences(PortalPlayerSnapshot player,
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
                wall.NeighborSlopeRef1 = SharedHelpers.RotateVertex(reference.PointA, pSin, pCos, px, py);
                wall.NeighborSlopeRef2 = SharedHelpers.RotateVertex(reference.PointB, pSin, pCos, px, py);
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
                _successors = new int[capacity];
                _hasPredecessor = new bool[capacity];
            }

            Span<int> successors = _successors.AsSpan(0, count);
            Span<bool> hasPredecessor = _hasPredecessor.AsSpan(0, count);
            successors.Fill(-1);
            hasPredecessor.Clear();

            // sector walls are not guaranteed to be in loop order, so search for each successor
            for (int i = 0; i < count; i++)
            {
                RenderableWall wall = walls[i];

                for (int n = 0; n < count; n++)
                {
                    RenderableWall next = walls[n];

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

                _bunches[bunchCount++] = new WallBunch(start, length - start, walls[i].XLeft, walls[last].XRight);
            }

            // XLeft never decreases along a chain and a cycle would need it to, except for zero width walls
            for (int i = 0; length < count && i < count; i++)
            {
                if (_chained.AsSpan(0, length).Contains(walls[i]))
                {
                    continue;
                }

                _chained[length] = walls[i];
                _bunches[bunchCount++] = new WallBunch(length++, 1, walls[i].XLeft, walls[i].XRight);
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
                WallComparer.Compare(_chained[a.Start], FindWallAtColumn(b, a.XLeft)) :
                WallComparer.Compare(FindWallAtColumn(a, b.XLeft), _chained[b.Start]);
        }

        // AI Assisted
        private RenderableWall FindWallAtColumn(in WallBunch bunch, int x)
        {
            int last = bunch.Start + bunch.Count - 1;
            int i = bunch.Start;

            while (i < last && _chained[i].XRight < x)
            {
                i++;
            }

            return _chained[i];
        }

        public static Span<RenderableWall> FilterOutWallsBehindPlayer(Span<RenderableWall> walls)
        {
            int j = 0;

            for (int i = 0; i < walls.Length; i++)
            {
                RenderableWall wall = walls[i];

                (float x1, float y1) = wall.R1;
                (float x2, float y2) = wall.R2;

                // In 2.5D Game Engines,
                // 1. Cull walls where both points are behind the player
                // 2. Cull walls where both points are to the right or to the left of the render cone
                // 3. Backface culling
                // See https://theforceengine.github.io/2020/05/16/DFRender1.html

                // wall fully behind the player
                if (y1 <= 0f && y2 <= 0f)
                {
                    continue;
                }

                if ((x1 < -y1 && x2 < -y2) || (x1 > y1 && x2 > y2))
                {
                    continue;
                }

                if (!wall.TwoSided && x2 * y1 < y2 * x1)
                {
                    continue;
                }

                walls[j] = wall;
                j++;
            }

            return walls[..j];
        }

        public void CalculateWallPlanes(scoped ReadOnlySpan<RenderableWall> walls, PortalPlayerSnapshot player, int frame)
        {
            float pz = player.Z;
            float yaw = player.Yaw;

            for (int i = 0; i < walls.Length; i++)
            {
                RenderableWall wall = walls[i];

                if (!wall.HasCachedState(frame, WallCacheState.PlaneCalculated))
                {
                    CalculateWallPlane(wall, pz, yaw);

                    wall.SetCachedState(frame, WallCacheState.PlaneCalculated);
                }
            }
        }

        private static Span<RenderableWall> FilterOutWallsOutsideView(Span<RenderableWall> walls)
        {
            // we remove walls that do not intersect the view

            int j = 0;

            for (int i = 0; i < walls.Length; i++)
            {
                RenderableWall wall = walls[i];

                if (!wall.IntersectsView)
                {
                    continue;
                }

                if (wall.YLeftFloor < wall.YLeftCeil)
                {
                    continue;
                }

                walls[j] = wall;
                j++;
            }

            return walls[..j];
        }

        public void CalculateWallPlane(RenderableWall wall, float pz, float yaw)
        {
            // calculate the x, y for the wall on the screen for both points
            float rx1 = wall.R1.X;
            float ry1 = wall.R1.Y;
            float rx2 = wall.R2.X;
            float ry2 = wall.R2.Y;

            Vector2 xProjV = new Vector2(_halfWidth) - new Vector2(rx1, rx2) / new Vector2(ry1, ry2) * _scale; // AI Assisted
            float xLeft = xProjV.X;
            float xRight = xProjV.Y;

            wall.IntersectsView = false;

            // part of the wall is in the back
            if (ry1 <= 0f || ry2 <= 0f)
            {
                float d2x = rx2 - rx1;
                float d2y = ry2 - ry1;

                bool intersectsL = MathFormulas.TryGetSegmentIntersectionZero2(-EngineConstants.CameraPlaneX, rx1, ry1, d2x, d2y,
                    out float xDistanceL, out float yDistanceL);

                bool intersectsR = MathFormulas.TryGetSegmentIntersectionZero2(EngineConstants.CameraPlaneX, rx2, ry2, -d2x, -d2y,
                    out float xDistanceR, out float yDistanceR);

                if (intersectsL && intersectsR)
                {
                    rx1 = xDistanceL;
                    ry1 = yDistanceL;

                    rx2 = xDistanceR;
                    ry2 = yDistanceR;

                    xLeft = 0;
                    xRight = width - 1;

                    wall.IntersectsView = true;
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
                    wall.IntersectsView = false;
                    return;
                }
            }

            Clamp(ref xLeft, ref xRight);

            if (xLeft >= xRight)
            {
                wall.IntersectsView = false;
                return;
            }

            // AI Assisted: a wall owns the columns whose ray crosses it (xLeft <= column < xRight),
            // so walls that share a vertex never claim the same column
            int xLeftInt = float.ConvertToIntegerNative<int>(MathF.Ceiling(xLeft));
            int xRightInt = xRight >= width - 1f ? width - 1 : float.ConvertToIntegerNative<int>(MathF.Ceiling(xRight)) - 1;

            if (xRightInt < xLeftInt)
            {
                wall.IntersectsView = false;
                return;
            }

            wall.IntersectsView = true;
            MathFormulas.ProjectEndpointsToColumns(width, xLeftInt, xRightInt, ref rx1, ref ry1, ref rx2, ref ry2);

            wall.C1 = new(rx1, ry1);
            wall.C2 = new(rx2, ry2);
            wall.AvgDepth = (ry1 + ry2) * 0.5f; // AI Assisted

            wall.XLeft = xLeftInt;
            wall.XRight = xRightInt;

            float sectorCeil = wall.Sector.Ceil - pz;
            float sectorFloor = wall.Sector.Floor - pz;

            // AI Assisted: pack (ceil/ry1, floor/ry1, ceil/ry2, floor/ry2) into one SIMD divide
            Vector4 denomV = new(ry1, ry1, ry2, ry2);
            Vector4 halfHeightV = new(_halfHeight);
            Vector4 heightV = new(height);
            Vector4 yawV = new(yaw);

            Vector4 flatNumeratorV = new(sectorCeil, sectorFloor, sectorCeil, sectorFloor);
            Vector4 flatPlaneV = halfHeightV - (flatNumeratorV / denomV - yawV) * heightV; // AI Assisted

            Vector128<int> xyzwV = Vector128.ConvertToInt32Native(flatPlaneV.AsVector128());

            wall.YLeftCeil = xyzwV[0];
            wall.YLeftFloor = xyzwV[1];
            wall.YRightCeil = xyzwV[2];
            wall.YRightFloor = xyzwV[3];

            // a sector with no floor/ceiling slope produces a sloped plane identical to the flat one. AI Assisted
            bool sectorSloped = wall.Sector.FloorSlope.HasValue || wall.Sector.CeilingSlope.HasValue;

            if (sectorSloped)
            {
                (float yFloorA, float yCeilA, float yFloorB, float yCeilB) = MathFormulas.CalculateSlopedFloorCeiling(wall.Sector, wall);

                Vector4 slopedNumeratorV = new(yCeilA - pz, yFloorA - pz, yCeilB - pz, yFloorB - pz);
                Vector4 slopedPlaneV = halfHeightV - (slopedNumeratorV / denomV - yawV) * heightV; // AI Assisted

                xyzwV = Vector128.ConvertToInt32Native(slopedPlaneV.AsVector128());

                wall.YLeftCeilSloped = xyzwV[0];
                wall.YLeftFloorSloped = xyzwV[1];
                wall.YRightCeilSloped = xyzwV[2];
                wall.YRightFloorSloped = xyzwV[3];
            }
            else
            {
                wall.YLeftCeilSloped = wall.YLeftCeil;
                wall.YLeftFloorSloped = wall.YLeftFloor;
                wall.YRightCeilSloped = wall.YRightCeil;
                wall.YRightFloorSloped = wall.YRightFloor;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            void Clamp(ref float xLeft, ref float xRight)
            {
                xLeft = Math.Clamp(xLeft, 0f, width - 1f);
                xRight = Math.Clamp(xRight, 0f, width - 1f);
            }
        }

        public static RenderableWall RotateWall(RenderableWall wall, float psin, float pcos, float px, float py)
        {
            Debug.Assert(wall.R1 == wall.PointA);
            Debug.Assert(wall.R2 == wall.PointB);

            Vector2 p1 = wall.R1;
            Vector2 p2 = wall.R2;

            wall.Length = Vector2.Distance(p1, p2);

            // rotate vertex points to face 'up' from player at (0, 0)
            wall.R1 = SharedHelpers.RotateVertex(p1, psin, pcos, px, py);
            wall.R2 = SharedHelpers.RotateVertex(p2, psin, pcos, px, py);

            return wall;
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
                Unsafe.SkipInit(out this);
                Start = start;
                Count = count;
                XLeft = xLeft;
                XRight = xRight;
                Compared = false;
            }
        }
    }
}
