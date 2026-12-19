using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;

namespace RenderingEngine.Engine;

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

        float height = calcCeil ? sector.Ceiling : sector.Floor;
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

    internal static (float FloorZ, float CeilingZ) CalculateZAtPoint(RenderableSector sector, Vector2 point, bool useNonRotatedCoordinates = false)
    {
        float ceilZ = sector.Ceiling;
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

    internal static (float floorZ_a, float ceilingZ_a, float floorZ_b, float ceilingZ_b) CalculateSlopedFloorCeiling(RenderableSector sector, RenderableWall parentWall)
    {
        (float floorZ_a, float ceilingZ_a) = CalculateZAtPoint(sector, parentWall.C1);
        (float floorZ_b, float ceilingZ_b) = CalculateZAtPoint(sector, parentWall.C2);

        return (floorZ_a, ceilingZ_a, floorZ_b, ceilingZ_b);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    // AI Assisted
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

        // don't draw beyond the bounds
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
