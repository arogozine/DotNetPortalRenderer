using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;

namespace RenderingEngine.Geometry;

// AI Assisted
internal static class SlopeMath
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Vector3 ToVector3(Vector2 p, float z)
    {
        return new Vector3(p, z);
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

    /// <summary>
    /// Try get intersection when player is at (0, 0)
    /// </summary>
    /// <param name="rayDirX">Camera X Direction from -1 to 1</param>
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

    /// <summary>
    /// slope heights at <paramref name="point"/> relative to the first line of the sector, in map coordinates
    /// </summary>
    internal static (float FloorZ, float CeilingZ) CalculateZAtPoint(RenderableSector sector, Vector2 point)
    {
        if (IsFlat(sector))
        {
            return (sector.Floor, sector.Ceiling);
        }

        RenderableWall firstWall = sector.Walls[0];

        return CalculateZAtPoint(sector, point, firstWall.PointA, firstWall.PointB);
    }

    internal static bool IsFlat(RenderableSector sector) => (sector.FloorSlope ?? 0f) == 0f && (sector.CeilingSlope ?? 0f) == 0f;

    /// <summary>
    /// slope heights at <paramref name="point"/> relative to an explicit reference line,
    /// independent of the shared rotated state of the sector's walls.
    /// </summary>
    internal static (float FloorZ, float CeilingZ) CalculateZAtPoint(RenderableSector sector, Vector2 point, Vector2 pointA, Vector2 pointB)
    {
        float ceilZ = sector.Ceiling;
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
        public required float FloorZIncrement { get; init; }
        public required float CeilZIncrement { get; init; }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static (float SectorHeight, float CeilingOffset, float FloorOffset) CalculatePortalOffsets(float floorA, float ceilA, float floorB, float ceilB)
    {
        float sectorHeight = ceilA - floorA;
        float floorOffset = floorB - floorA;
        float ceilOffset = ceilB - ceilA;

        if (floorOffset < 0f)
        {
            floorOffset = 0f;
        }

        if (ceilOffset > 0f)
        {
            ceilOffset = 0f;
        }

        if (ceilOffset < -sectorHeight)
        {
            ceilOffset = -sectorHeight;
        }

        if (floorOffset > sectorHeight)
        {
            floorOffset = sectorHeight;
        }

        return (sectorHeight, ceilOffset, floorOffset);
    }
}
