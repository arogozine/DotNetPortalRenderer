using SoftwareRendererModels;
using System.Numerics;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using Tooling;

namespace RenderingEngine.Engine
{
    internal static class MathFormulas
    {

        public static Vector256<uint> Modulo(Vector256<uint> numerator, Vector256<uint> divisor)
        {
            if (Avx2.IsSupported)
            {
                Vector256<uint> quotient = numerator / divisor;
                Vector256<uint> multiplied = Avx2.MultiplyLow(quotient, divisor);
                return Avx2.Subtract(numerator, multiplied);
            }
            else
            {
                Vector256<uint> quotient = numerator / divisor;
                Vector256<uint> multiplied = quotient * divisor;
                return numerator - multiplied;
            }
        }

        public static Vector128<uint> Modulo(Vector128<uint> numerator, Vector128<uint> divisor)
        {
            if (Avx2.IsSupported)
            {
                Vector128<uint> quotient = numerator / divisor;
                Vector128<uint> multiplied = Sse41.MultiplyLow(quotient, divisor);
                return Avx2.Subtract(numerator, multiplied);
            }
            else
            {
                Vector128<uint> quotient = numerator / divisor;
                Vector128<uint> multiplied = quotient * divisor;
                return numerator - multiplied;
            }
        }

        public static unsafe (uint min, uint max) GetMinMaxValue<I>(uint* ptr, int count)
            where I : IMemoryAlignment
        {
            uint max_agg = uint.MinValue;
            uint min_agg = uint.MaxValue;

            if (Vector256.IsHardwareAccelerated && count > Vector256<int>.Count)
            {
                while (count > Vector256<uint>.Count)
                {
                    (uint min, uint max) = GetMinMaxValue(I.Load256(ptr));

                    max_agg = Max(max_agg, max);
                    min_agg = Min(min_agg, min);

                    ptr += Vector256<uint>.Count;
                    count -= Vector256<uint>.Count;
                }
            }

            while (count > 0)
            {
                max_agg = Max(max_agg, *ptr);
                min_agg = Min(min_agg, *ptr);

                ptr++;
                count--;
            }

            return (min_agg, max_agg);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static (uint min, uint max) GetMinMaxValue(Vector128<uint> value)
        {
            if (Sse41.IsSupported)
            {
                Vector128<uint> sMin = Sse2.Shuffle(value, 0b01_00_11_10);
                Vector128<uint> sMax = Sse2.Shuffle(value, 0b01_00_11_10);
                Vector128<uint> vMin = Sse41.Min(value, sMin);
                Vector128<uint> vMax = Sse41.Max(value, sMax);

                sMin = Sse2.Shuffle(vMin, 0b10_11_00_01);
                sMax = Sse2.Shuffle(vMax, 0b10_11_00_01);
                vMin = Sse41.Min(vMin, sMin);
                vMax = Sse41.Max(vMax, sMax);

                return (vMin.ToScalar(), vMax.ToScalar());
            }
            else
            {
                Vector128<uint> vMin = Vector128.MinNative(value, Vector128.ShuffleNative(value, Vector128.Create(2u, 3u, 0u, 1u)));
                Vector128<uint> vMax = Vector128.MaxNative(value, Vector128.ShuffleNative(value, Vector128.Create(2u, 3u, 0u, 1u)));
                vMin = Vector128.MinNative(vMin, Vector128.ShuffleNative(vMin, Vector128.Create(1u, 0u, 3u, 2u)));
                vMax = Vector128.MaxNative(vMax, Vector128.ShuffleNative(vMax, Vector128.Create(1u, 0u, 3u, 2u)));
                return (vMin.ToScalar(), vMax.ToScalar());
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static (int min, int max) GetMinMaxValue(Vector128<int> value)
        {
            if (Sse41.IsSupported)
            {
                Vector128<int> sMin = Sse2.Shuffle(value, 0b01_00_11_10);
                Vector128<int> sMax = Sse2.Shuffle(value, 0b01_00_11_10);
                Vector128<int> vMin = Sse41.Min(value, sMin);
                Vector128<int> vMax = Sse41.Max(value, sMax);

                sMin = Sse2.Shuffle(vMin, 0b10_11_00_01);
                sMax = Sse2.Shuffle(vMax, 0b10_11_00_01);
                vMin = Sse41.Min(vMin, sMin);
                vMax = Sse41.Max(vMax, sMax);

                return (vMin.ToScalar(), vMax.ToScalar());
            }
            else
            {
                Vector128<int> vMin = Vector128.MinNative(value, Vector128.ShuffleNative(value, Vector128.Create(2, 3, 0, 1)));
                Vector128<int> vMax = Vector128.MaxNative(value, Vector128.ShuffleNative(value, Vector128.Create(2, 3, 0, 1)));
                vMin = Vector128.MinNative(vMin, Vector128.ShuffleNative(vMin, Vector128.Create(1, 0, 3, 2)));
                vMax = Vector128.MaxNative(vMax, Vector128.ShuffleNative(vMax, Vector128.Create(1, 0, 3, 2)));

                return (vMin.ToScalar(), vMax.ToScalar());
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static (int min, int max) GetMinMaxValue(Vector256<int> v)
        {
            Vector128<int> lo = v.GetLower();
            Vector128<int> hi = v.GetUpper();

            Vector128<int> vMin = Sse41.IsSupported ? Sse41.Min(lo, hi) : Vector128.Min(lo, hi);
            Vector128<int> vMax = Sse41.IsSupported ? Sse41.Max(lo, hi) : Vector128.Max(lo, hi);

            if (Sse41.IsSupported)
            {
                Vector128<int> sMin = Sse2.Shuffle(vMin.AsInt32(), 0b01_00_11_10).AsInt32();
                Vector128<int> sMax = Sse2.Shuffle(vMax.AsInt32(), 0b01_00_11_10).AsInt32();
                vMin = Sse41.Min(vMin, sMin);
                vMax = Sse41.Max(vMax, sMax);

                sMin = Sse2.Shuffle(vMin.AsInt32(), 0b10_11_00_01).AsInt32();
                sMax = Sse2.Shuffle(vMax.AsInt32(), 0b10_11_00_01).AsInt32();
                vMin = Sse41.Min(vMin, sMin);
                vMax = Sse41.Max(vMax, sMax);
            }
            else
            {
                // fallback
                vMin = Vector128.MinNative(vMin, Vector128.ShuffleNative(vMin, Vector128.Create(2, 3, 0, 1)));
                vMax = Vector128.MinNative(vMax, Vector128.ShuffleNative(vMax, Vector128.Create(2, 3, 0, 1)));
                vMin = Vector128.MinNative(vMin, Vector128.ShuffleNative(vMin, Vector128.Create(1, 0, 3, 2)));
                vMax = Vector128.MinNative(vMax, Vector128.ShuffleNative(vMax, Vector128.Create(1, 0, 3, 2)));
            }

            return (vMin.ToScalar(), vMax.ToScalar());
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static (uint Min, uint Max) GetMinMaxValue(Vector256<uint> v)
        {
            Vector128<uint> lo = v.GetLower();
            Vector128<uint> hi = v.GetUpper();

            Vector128<uint> vMin = Sse41.IsSupported ? Sse41.Min(lo, hi) : Vector128.Min(lo, hi);
            Vector128<uint> vMax = Sse41.IsSupported ? Sse41.Max(lo, hi) : Vector128.Max(lo, hi);

            if (Sse41.IsSupported)
            {
                Vector128<uint> sMin = Sse2.Shuffle(vMin, 0b01_00_11_10);
                Vector128<uint> sMax = Sse2.Shuffle(vMax, 0b01_00_11_10);
                vMin = Sse41.Min(vMin, sMin);
                vMax = Sse41.Max(vMax, sMax);

                sMin = Sse2.Shuffle(vMin, 0b10_11_00_01);
                sMax = Sse2.Shuffle(vMax, 0b10_11_00_01);
                vMin = Sse41.Min(vMin, sMin);
                vMax = Sse41.Max(vMax, sMax);
            }
            else
            {
                // fallback
                vMin = Vector128.MinNative(vMin, Vector128.ShuffleNative(vMin, Vector128.Create(2u, 3u, 0u, 1u)));
                vMax = Vector128.MinNative(vMax, Vector128.ShuffleNative(vMax, Vector128.Create(2u, 3u, 0u, 1u)));
                vMin = Vector128.MinNative(vMin, Vector128.ShuffleNative(vMin, Vector128.Create(1u, 0u, 3u, 2u)));
                vMax = Vector128.MinNative(vMax, Vector128.ShuffleNative(vMax, Vector128.Create(1u, 0u, 3u, 2u)));
            }

            return (vMin.ToScalar(), vMax.ToScalar());
        }


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static int Max(int a, int b) => a > b ? a : b;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static int Min(int a, int b) => a < b ? a : b;


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static uint Max(uint a, uint b) => a > b ? a : b;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static uint Min(uint a, uint b) => a < b ? a : b;


        internal static Vector3 ToVector3(Vector2 p, float z)
        {
            return new Vector3(p, z);
        }

        
        internal static void FindIntersectionVectorZero(
            Vector<float> numerator,
            Vector<float> nX, // plane normal
            Vector<float> nY,
            Vector<float> nZ,
            Vector<float> lineDirectionX,
            Vector<float> lineDirectionY,
            Vector<float> lineDirectionZ,
            out Vector<float> intersectionX,
            out Vector<float> intersectionY)
        {
            Vector<float> denominator = Vector.FusedMultiplyAdd(lineDirectionZ, nZ,
                Vector.FusedMultiplyAdd(lineDirectionX, nX, lineDirectionY * nY));
            Vector<float> t = numerator / denominator;

            intersectionX = lineDirectionX * t;
            intersectionY = lineDirectionY * t;
        }
        
        internal static Vector<float> PrecalculateDenominator(
            Vector<float> nX, // plane normal
            Vector<float> nY,
            Vector<float> nZ,
            Vector<float> pX, // plane point
            Vector<float> pY,
            Vector<float> pZ,
            Vector<float> linePointZ)
        {
            Vector<float> ptpZ = pZ - linePointZ; 
            
            return Vector.FusedMultiplyAdd(ptpZ, nZ, Vector.FusedMultiplyAdd(pX, nX, pY * nY));
        }

        internal static void FindIntersectionVectorZero(
            Vector<float> nX, // plane normal
            Vector<float> nY,
            Vector<float> nZ,
            Vector<float> pX, // plane point
            Vector<float> pY,
            Vector<float> pZ,
            Vector<float> linePointZ,
            Vector<float> lineDirectionX,
            Vector<float> lineDirectionY,
            Vector<float> lineDirectionZ,
            out Vector<float> intersectionX,
            out Vector<float> intersectionY)
        {
            Vector<float> denominator = Vector.FusedMultiplyAdd(lineDirectionZ, nZ, Vector.FusedMultiplyAdd(lineDirectionX, nX, lineDirectionY * nY));

            Vector<float> ptpZ = pZ - linePointZ;

            Vector<float> numerator = Vector.FusedMultiplyAdd(ptpZ, nZ, Vector.FusedMultiplyAdd(pX, nX, pY * nY));

            Vector<float> t = numerator / denominator;

            intersectionX = lineDirectionX * t;
            intersectionY = lineDirectionY * t;
        }

        internal static (Vector3 Point1, Vector3 Normal) CalculatePlaneNormalCeil(RenderableSector sector)
        {
            return CalculatePlaneNormal(sector, true);
        }

        internal static (Vector3 Point1, Vector3 Normal) CalculatePlaneNormalFloor(RenderableSector sector)
        {
            return CalculatePlaneNormal(sector, false);
        }

        internal static (Vector3 Point1, Vector3 Normal) CalculatePlaneNormal(RenderableSector sector, bool calcCeil)
        {
            // We need 3 points, with at least two distinct values for Z
            // We take point 1 and point 2 from the first wall (wall that is the "hinge"/start for the slope)
            // Then we search for a 3rd point that has a unique Z

            RenderableWall wall0 = sector.Walls[0];
            RenderableWall wall1 = sector.Walls[1];

            Vector2 p1 = wall0.R1;
            Vector2 p2 = wall1.R1;
            Vector2 p3 = p2;

            // AI Assisted: mirrored copies hold transformed coordinates, so "equal" has to allow for rounding
            const float tolerance = 1e-3f;
            bool sameX = MathF.Abs(wall0.PointA.X - wall1.PointA.X) < tolerance;
            bool sameY = MathF.Abs(wall0.PointA.Y - wall1.PointA.Y) < tolerance;

            float height = calcCeil ? sector.Ceil : sector.Floor;
            float p3z = height;

            for (int i = 2; i < sector.Walls.Length && p3z == height; i++)
            {
                RenderableWall wallI = sector.Walls[i];

                if (sameX && MathF.Abs(wallI.PointA.X - wall0.PointA.X) < tolerance)
                {
                    continue;
                }

                if (sameY && MathF.Abs(wallI.PointA.Y - wall0.PointA.Y) < tolerance)
                {
                    continue;
                }

                p3 = wallI.R1;
                (float floorZ, float ceilZ) = CalculateZAtPoint(sector, wallI.PointA, true);

                p3z = calcCeil ? ceilZ : floorZ;
            }

            Vector3 p1v = ToVector3(p1, height);
            Vector3 p2v = ToVector3(p2, height);
            Vector3 p3v = ToVector3(p3, p3z);

            Vector3 vec1 = p2v - p1v;
            Vector3 vec2 = p3v - p1v;

            return (p1v, Vector3.Cross(vec1, vec2));
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="planePoint">A point on the plane</param>
        /// <param name="planeNormal">The normal vector of the plane</param>
        /// <param name="linePoint">A point on the line (ray origin)</param>
        /// <param name="intersectionPoint">The resulting intersection point</param>
        internal static void FindIntersection(
            Vector3 planePoint,
            Vector3 planeNormal,
            Vector3 linePoint,
            Vector3 lineDirection,
            out Vector3 intersectionPoint)
        {
            float denominator = Vector3.Dot(lineDirection, planeNormal);

            Vector3 pointToPlaneVector = planePoint - linePoint;

            float t = Vector3.Dot(pointToPlaneVector, planeNormal) / denominator;

            intersectionPoint = linePoint + lineDirection * t;
        }

        /// <summary>
        /// Try get intersection when player is at (0, 0)
        /// </summary>
        /// <param name="rayDirX">Camera X Direction from -1 to 1</param>
        /// <param name="rx1"></param>
        /// <param name="ry1"></param>
        /// <param name="d2x"></param>
        /// <param name="d2y"></param>
        /// <param name="distanceX">Intersection X Coordinate</param>
        /// <param name="distanceY">Intersection Y Coordinate</param>
        /// <returns>Whether or not ray intersects wall</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool TryGetSegmentIntersectionZero2(
            float rayDirX,
            float rx1, float ry1,
            float d2x, float d2y,
            out float distanceX,
            out float distanceY)
        {
            Unsafe.SkipInit(out distanceX);
            Unsafe.SkipInit(out distanceY);

            float denominator = MathF.FusedMultiplyAdd(rayDirX, d2y, -d2x);

            if (MathF.Abs(denominator) < float.Epsilon)
            {
                return false;
            }

            float u = (rx1 - ry1 * rayDirX) / denominator;

            if (u < 0f || u > 1f)
            {
                return false;
            }

            float t = MathF.FusedMultiplyAdd(rx1, d2y, -ry1 * d2x) / denominator;

            if (t < 0f)
            {
                return false;
            }

            distanceY = t;
            distanceX = t * rayDirX;

            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static (float CameraRay, float CameraRayIncr, float t1, float d2y, float d2x) CalculateCameraRay(IWallLike wall, int width, int wallFromX)
        {
            float cameraWidthIncr = 2.0f / width;
            float rx1 = wall.R1.X;
            float ry1 = wall.R1.Y;
            float d2x = wall.R2.X - rx1;
            float d2y = wall.R2.Y - ry1;
            float t1 = MathF.FusedMultiplyAdd(rx1, d2y, -ry1 * d2x);
            float cameraRay = -1f;
            cameraRay += cameraWidthIncr * wallFromX;

            return (cameraRay, cameraWidthIncr, t1, d2y, d2x);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static (float TextureLocation, float FromToYDist) CalculateDistance(
            IWallLike sprite,
            float cameraRay,
            float t1, float d2y, float d2x)
        {
            float denominator = MathF.FusedMultiplyAdd(cameraRay, d2y, -d2x);
            float fromToYDist = t1 / denominator;
            float fromToXDist = fromToYDist * cameraRay;

            float distX = fromToXDist - sprite.R1.X;
            float distY = fromToYDist - sprite.R1.Y;

            float textureXLocation = MathF.Sqrt(distX * distX + distY * distY);

            return (textureXLocation, fromToYDist);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static (float X, float Y) CalculateRayIntersection(float cameraRay, float t1, float d2y, float d2x)
        {
            float denominator = MathF.FusedMultiplyAdd(cameraRay, d2y, -d2x);
            float fromToYDist = t1 / denominator;
            float fromToXDist = fromToYDist * cameraRay;

            return (fromToXDist, fromToYDist);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static (Vector<float> X, Vector<float> Y) CalculateRayIntersection(Vector<float> cameraRay, Vector<float> t1, Vector<float> d2y, Vector<float> d2x)
        {
            Vector<float> denominator = Vector.FusedMultiplyAdd(cameraRay, d2y, -d2x);
            Vector<float> fromToYDist = t1 / denominator;
            Vector<float> fromToXDist = fromToYDist * cameraRay;

            return (fromToXDist, fromToYDist);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static float CalculateDistance2(float cameraRay, float t1, float d2y, float d2x)
        {
            float denominator = MathF.FusedMultiplyAdd(cameraRay, d2y, -d2x);
            float fromToYDist = t1 / denominator;

            return fromToYDist;
        }

        internal static (float FloorZ, float CeilingZ) CalculateZAtPoint(RenderableSector sector, Vector2 point, bool useNonRotatedCoordinates = false)
        {
            float ceilZ = sector.Ceil;
            float floorZ = sector.Floor;
            float floorSlope = sector.FloorSlope ?? 0f;
            float ceilingSlope = sector.CeilingSlope ?? 0f;

            if (floorSlope == 0f && ceilingSlope == 0f)
            {
                return (floorZ, ceilZ);
            }

            // PointA and PointB of first line
            RenderableWall firstWall = sector.Walls[0];
            Vector2 pointA = useNonRotatedCoordinates ? firstWall.PointA : firstWall.R1;
            Vector2 pointB = useNonRotatedCoordinates ? firstWall.PointB : firstWall.R2;

            return CalculateZAtPoint(sector, point, pointA, pointB);
        }

        /// <summary>
        /// AI Assisted: slope heights at <paramref name="point"/> relative to an explicit reference line,
        /// independent of the shared rotated state of the sector's walls.
        /// </summary>
        internal static (float FloorZ, float CeilingZ) CalculateZAtPoint(RenderableSector sector, Vector2 point, Vector2 pointA, Vector2 pointB)
        {
            float ceilZ = sector.Ceil;
            float floorZ = sector.Floor;
            float floorSlope = sector.FloorSlope ?? 0f;
            float ceilingSlope = sector.CeilingSlope ?? 0f;

            if (floorSlope == 0f && ceilingSlope == 0f)
            {
                return (floorZ, ceilZ);
            }

            Vector2 dist = pointB - pointA;

            float distance = dist.Length();

            if (distance == 0f)
            {
                return (floorZ, ceilZ);
            }

            // compute signed perpendicular from the reference line
            Vector2 offsetVec = point - pointA;
            float offset = dist.X * offsetVec.Y - dist.Y * offsetVec.X;

            if (sector.Settings.HasFlag(MapSectorSettings.SlopeCeiling))
            {
                ceilZ += (ceilingSlope * offset) / distance;
            }

            if (sector.Settings.HasFlag(MapSectorSettings.SlopeFloor))
            {
                floorZ += (floorSlope * offset) / distance;
            }

            return (floorZ, ceilZ);
        }

        public readonly ref struct FloorCeilSlope
        {
            public required float FloorZ { get; init; }
            public required float CeilZ { get; init; }
            public required float FloorZIncrament { get; init; }
            public required float CeilZIncrament { get; init; }
        }

        internal static (float floorZ_a, float ceilingZ_a, float floorZ_b, float ceilingZ_b) CalculateSlopedFloorCeiling(RenderableSector sector, RenderableWall parentWall)
        {
            (float floorZ_a, float ceilingZ_a) = CalculateZAtPoint(sector, parentWall.C1);
            (float floorZ_b, float ceilingZ_b) = CalculateZAtPoint(sector, parentWall.C2);

            return (floorZ_a, ceilingZ_a, floorZ_b, ceilingZ_b);
        }

        internal static RenderablePlaneInfo CalculateLeftWallYPlaneInfo2(
            ReadOnlySpan<RenderableSector> sectors, RenderableWall wall, int wallFromXOffset)
        {
            float wallLengthX = Math.Max(wall.XRight - wall.XLeft, 1); // AI Assisted
            float wallStartY = wall.YLeftCeil;
            float ceilDistIncr = (wall.YRightCeil - wallStartY) / wallLengthX;

            float wallEndY = wall.YLeftFloor;
            float floorDistIncr = (wall.YRightFloor - wallEndY) / wallLengthX;

            float wallStartYSloped = wall.YLeftCeilSloped;
            float ceilDistIncrSloped = (wall.YRightCeilSloped - wallStartYSloped) / wallLengthX;

            float wallEndYSloped = wall.YLeftFloorSloped;
            float floorDistIncrSloped = (wall.YRightFloorSloped - wallEndYSloped) / wallLengthX;


            float? portalFromStartY = null, portalToStartY = null;
            float? portalFromIncr = null, portalToIncr = null;

            RenderableSector sector = wall.Sector;
            RenderableSector? neighborSector = wall.IsPortal ? sectors[wall.Neighbor!.Value] : null;

            bool wallSloped = neighborSector is not null && (sector.Settings.Sloped || neighborSector.Settings.Sloped);

            if (wallSloped)
            {
                float sectorHeight = sector.Ceil - sector.Floor;

                float portalFromEndY;
                float portalToEndY;

                // starting slope
                {

                    (float p_floorZ_a, float p_ceilingZ_a) = CalculateZAtPoint(neighborSector!, wall.C1, wall.NeighborSlopeRef1, wall.NeighborSlopeRef2);
                    (float p_floorZ_b, float p_ceilingZ_b) = CalculateZAtPoint(neighborSector!, wall.C2, wall.NeighborSlopeRef1, wall.NeighborSlopeRef2);

                    float pixelsPerHeightStart = (wall.YLeftFloor - wall.YLeftCeil) / sectorHeight;
                    float pixelsPerHeightEnd = (wall.YRightFloor - wall.YRightCeil) / sectorHeight;

                    float ceilOffsetStart = p_ceilingZ_a - sector.Ceil;
                    float floorOffsetStart = p_floorZ_a - sector.Floor;

                    float ceilOffsetEnd = p_ceilingZ_b - sector.Ceil;
                    float floorOffsetEnd = p_floorZ_b - sector.Floor;

                    float ceilPixelOffsetStart = pixelsPerHeightStart * ceilOffsetStart;
                    float floorPixelOffsetStart = pixelsPerHeightStart * floorOffsetStart;

                    float ceilPixelOffsetEnd = pixelsPerHeightEnd * ceilOffsetEnd;
                    float floorPixelOffsetEnd = pixelsPerHeightEnd * floorOffsetEnd;

                    portalFromStartY = wall.YLeftCeil - ceilPixelOffsetStart;
                    portalToStartY = wall.YLeftFloor - floorPixelOffsetStart;
                    portalFromEndY = wall.YRightCeil - ceilPixelOffsetEnd;
                    portalToEndY = wall.YRightFloor - floorPixelOffsetEnd;
                }

                portalFromIncr = (portalFromEndY - portalFromStartY.Value) / wallLengthX;
                portalToIncr = (portalToEndY - portalToStartY.Value) / wallLengthX;

                if (wallFromXOffset != 0)
                {
                    portalFromStartY += wallFromXOffset * portalFromIncr;
                    portalToStartY += wallFromXOffset * portalToIncr;
                }

            }

            if (wallFromXOffset != 0)
            {
                wallEndYSloped += wallFromXOffset * floorDistIncrSloped;
                wallStartYSloped += wallFromXOffset * ceilDistIncrSloped;
            }

            if (wallFromXOffset != 0)
            {
                wallEndY += wallFromXOffset * floorDistIncr;
                wallStartY += wallFromXOffset * ceilDistIncr;
            }

            return new RenderablePlaneInfo
            {
                WallStartY = wallStartY,
                WallEndY = wallEndY,
                CeilDistIncr = ceilDistIncr,
                FloorDistIncr = floorDistIncr,

                WallStartYSloped = wallStartYSloped,
                WallEndYSloped = wallEndYSloped,
                CeilDistIncrSloped = ceilDistIncrSloped,
                FloorDistIncrSloped = floorDistIncrSloped,


                PortalStartY = portalFromStartY,
                PortalEndY = portalToStartY,
                PortalStartIncr = portalFromIncr,
                PortalEndIncr = portalToIncr
            };
        }
        internal static RenderablePlaneInfo CalculateLeftWallYPlaneInfo(RenderableWall wall, int wallFromXOffset, float scale)
        {
            float wallLengthX = Math.Max(wall.XRight - wall.XLeft, 1); // AI Assisted
            float wallStartY = wall.YLeftCeil * scale;
            float ceilDistIncr = (wall.YRightCeil * scale - wallStartY) / wallLengthX;

            float wallEndY = wall.YLeftFloor * scale;
            float floorDistIncr = (wall.YRightFloor * scale - wallEndY) / wallLengthX;

            if (wallFromXOffset != 0)
            {
                wallEndY += wallFromXOffset * floorDistIncr;
                wallStartY += wallFromXOffset * ceilDistIncr;
            }

            return new RenderablePlaneInfo
            {
                WallStartY = wallStartY,
                WallEndY = wallEndY,
                CeilDistIncr = ceilDistIncr,
                FloorDistIncr = floorDistIncr,
                FloorDistIncrSloped = 0,
                CeilDistIncrSloped = 0,
                WallStartYSloped = 0,
                WallEndYSloped = 0
            };
        }


        internal static RenderablePlaneInfo CalculateLeftWallYPlaneInfo(RenderableWall wall, int wallFromXOffset)
        {
            float wallLengthX = Math.Max(wall.XRight - wall.XLeft, 1); // AI Assisted
            float wallStartY = wall.YLeftCeil;
            float ceilDistIncr = (wall.YRightCeil - wallStartY) / wallLengthX;

            float wallEndY = wall.YLeftFloor;
            float floorDistIncr = (wall.YRightFloor - wallEndY) / wallLengthX;

            if (wallFromXOffset != 0)
            {
                wallEndY += wallFromXOffset * floorDistIncr;
                wallStartY += wallFromXOffset * ceilDistIncr;
            }

            return new RenderablePlaneInfo
            {
                WallStartY = wallStartY,
                WallEndY = wallEndY,
                CeilDistIncr = ceilDistIncr,
                FloorDistIncr = floorDistIncr,
                FloorDistIncrSloped = 0,
                CeilDistIncrSloped = 0,
                WallStartYSloped = 0,
                WallEndYSloped = 0
            };
        }

        internal static RenderablePlaneInfo CalculateLeftWallYPlaneInfo(IWallLike sprite, int wallFromXOffset)
        {
            float wallLengthX = sprite.XRight - sprite.XLeft;
            float wallStartY = sprite.YLeftCeil;
            float ceilDistIncr = (sprite.YRightCeil - wallStartY) / wallLengthX;

            float wallEndY = sprite.YLeftFloor;
            float floorDistIncr = (sprite.YRightFloor - wallEndY) / wallLengthX;

            if (wallFromXOffset != 0)
            {
                wallEndY += wallFromXOffset * floorDistIncr;
                wallStartY += wallFromXOffset * ceilDistIncr;
            }

            return new RenderablePlaneInfo
            {
                WallStartY = wallStartY,
                WallEndY = wallEndY,
                CeilDistIncr = ceilDistIncr,
                FloorDistIncr = floorDistIncr,
                WallStartYSloped = 0,
                WallEndYSloped = 0,
                CeilDistIncrSloped = 0,
                FloorDistIncrSloped = 0
            };
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static float ClampAngle(float angle)
        {
            const float twoPi = 2 * MathF.PI;

            Debug.Assert(angle > twoPi * -2f);
            Debug.Assert(angle < twoPi * 2f);

            while (angle > twoPi)
            {
                angle -= twoPi;
            }

            while (angle < 0f)
            {
                angle += twoPi;
            }

            return angle;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static Vector<float> ClampAngle(Vector<float> angles)
        {
            // AI Assisted

            const float twoPi = 2 * MathF.PI;
            Vector<float> twoPiVec = Vector.Create(twoPi);

            // angle mod twoPi, floored so the result is always in [0, twoPi)
            Vector<float> quotient = angles / twoPiVec;
            Vector<float> flooredQuotient = Vector.Floor(quotient);
            Vector<float> result = angles - twoPiVec * flooredQuotient;

            return result;
        }

        internal static bool CalculatePlaneIntersectionsForWall(int width, float xLeft, float xRight, ref float rx1, ref float ry1, ref float rx2, ref float ry2)
        {
            // Nothing To Render
            if (float.ConvertToIntegerNative<int>(xLeft) == float.ConvertToIntegerNative<int>(xRight))
            {
                return false;
            }

            ProjectEndpointsToColumns(width, xLeft, xRight, ref rx1, ref ry1, ref rx2, ref ry2);

            return true;
        }

        // AI Assisted: moves each endpoint along the wall to where the ray of its screen column crosses it
        internal static void ProjectEndpointsToColumns(int width, float xLeft, float xRight, ref float rx1, ref float ry1, ref float rx2, ref float ry2)
        {
            float cameraWidthIncr = 2.0f / width;

            float d2x = rx2 - rx1;
            float d2y = ry2 - ry1;

            float rayDirLeft = MathF.FusedMultiplyAdd(cameraWidthIncr, xLeft, -1f);
            float rayDirRight = MathF.FusedMultiplyAdd(cameraWidthIncr, xRight, -1f);

            bool intersectsL = TryGetSegmentIntersectionZero2(rayDirLeft, rx1, ry1, d2x, d2y,
                out float xDistanceL, out float yDistanceL);

            bool intersectsR = TryGetSegmentIntersectionZero2(rayDirRight, rx2, ry2, -d2x, -d2y,
                out float xDistanceR, out float yDistanceR);

            if (intersectsL && intersectsR)
            {
                rx1 = xDistanceL;
                ry1 = yDistanceL;

                rx2 = xDistanceR;
                ry2 = yDistanceR;
            }
            else if (intersectsL)
            {
                rx1 = xDistanceL;
                ry1 = yDistanceL;
            }
            else if (intersectsR)
            {
                rx2 = xDistanceR;
                ry2 = yDistanceR;
            }

        }

    }
}
