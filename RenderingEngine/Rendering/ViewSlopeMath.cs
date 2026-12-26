using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Geometry;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Walls;

namespace RenderingEngine.Rendering;

// AI Assisted
/// <summary>
/// slope calculations in the rotated space of the current view, which read the wall frames of a renderer
/// </summary>
internal static class ViewSlopeMath
{
    internal static (Vector3 Point1, Vector3 Normal) CalculatePlaneNormalCeil(RenderableSector sector, WallFrameBuffer walls)
    {
        return CalculatePlaneNormal(sector, true, walls);
    }

    internal static (Vector3 Point1, Vector3 Normal) CalculatePlaneNormalFloor(RenderableSector sector, WallFrameBuffer walls)
    {
        return CalculatePlaneNormal(sector, false, walls);
    }

    internal static (Vector3 Point1, Vector3 Normal) CalculatePlaneNormal(RenderableSector sector, bool calcCeil, WallFrameBuffer walls)
    {
        // We need 3 points, with at least two distinct values for Z
        // We take point 1 and point 2 from the first wall (wall that is the "hinge"/start for the slope)
        // Then we search for a 3rd point that has a unique Z

        RenderableWall wall0 = sector.Walls[0];
        ref WallFrame wall0Frame = ref walls.For(wall0);
        RenderableWall wall1 = sector.Walls[1];
        ref WallFrame wall1Frame = ref walls.For(wall1);

        Vector2 p1 = wall0Frame.R1;
        Vector2 p2 = wall1Frame.R1;
        Vector2 p3 = p2;

        // mirrored copies hold transformed coordinates, so "equal" has to allow for rounding
        const float tolerance = 1e-3f;
        bool sameX = MathF.Abs(wall0.PointA.X - wall1.PointA.X) < tolerance;
        bool sameY = MathF.Abs(wall0.PointA.Y - wall1.PointA.Y) < tolerance;

        float height = calcCeil ? sector.Ceiling : sector.Floor;
        float p3z = height;

        for (int i = 2; i < sector.Walls.Length && p3z == height; i++)
        {
            RenderableWall wallI = sector.Walls[i];
            ref WallFrame wallIFrame = ref walls.For(wallI);

            if (sameX && MathF.Abs(wallI.PointA.X - wall0.PointA.X) < tolerance)
            {
                continue;
            }

            if (sameY && MathF.Abs(wallI.PointA.Y - wall0.PointA.Y) < tolerance)
            {
                continue;
            }

            p3 = wallIFrame.R1;
            (float floorZ, float ceilZ) = SlopeMath.CalculateZAtPoint(sector, wallI.PointA);

            p3z = calcCeil ? ceilZ : floorZ;
        }

        Vector3 p1v = SlopeMath.ToVector3(p1, height);
        Vector3 p2v = SlopeMath.ToVector3(p2, height);
        Vector3 p3v = SlopeMath.ToVector3(p3, p3z);

        Vector3 vec1 = p2v - p1v;
        Vector3 vec2 = p3v - p1v;

        return (p1v, Vector3.Cross(vec1, vec2));
    }

    /// <summary>
    /// slope heights at <paramref name="point"/> relative to the first line of the sector, in the rotated space of the current view
    /// </summary>
    internal static (float FloorZ, float CeilingZ) CalculateZAtRotatedPoint(RenderableSector sector, Vector2 point, WallFrameBuffer walls)
    {
        if (SlopeMath.IsFlat(sector))
        {
            return (sector.Floor, sector.Ceiling);
        }

        ref WallFrame firstWallFrame = ref walls.For(sector.Walls[0]);

        return SlopeMath.CalculateZAtPoint(sector, point, firstWallFrame.R1, firstWallFrame.R2);
    }

    internal static (float floorZ_a, float ceilingZ_a, float floorZ_b, float ceilingZ_b) CalculateSlopedFloorCeiling(RenderableSector sector, RenderableWall parentWall, WallFrameBuffer walls)
    {
        ref WallFrame parentWallFrame = ref walls.For(parentWall);
        (float floorZ_a, float ceilingZ_a) = CalculateZAtRotatedPoint(sector, parentWallFrame.C1, walls);
        (float floorZ_b, float ceilingZ_b) = CalculateZAtRotatedPoint(sector, parentWallFrame.C2, walls);

        return (floorZ_a, ceilingZ_a, floorZ_b, ceilingZ_b);
    }
}
