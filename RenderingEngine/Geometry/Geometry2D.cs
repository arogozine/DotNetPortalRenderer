using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;

namespace RenderingEngine.Geometry;

internal static class Geometry2D
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Vector2 RotateVertexAroundPoint(
        float x, float y,
        float sin, float cos,
        float px, float py)
    {
        x -= px;
        y -= py;

        float rx1 = MathF.FusedMultiplyAdd(x, sin, -y * cos);
        float ry1 = MathF.FusedMultiplyAdd(x, cos, +y * sin);

        return new Vector2(rx1 + px, ry1 + py);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Vector2 RotateVertex(
        Vector2 p,
        float sin, float cos,
        float px, float py)
    {
        (float x, float y) = p;

        x -= px;
        y -= py;

        float rx1 = MathF.FusedMultiplyAdd(x, sin, -y * cos);
        float ry1 = MathF.FusedMultiplyAdd(x, cos, y * sin);

        return new(rx1, ry1);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Vector2 RotateVertex(
        float x, float y,
        float sin, float cos,
        float px, float py)
    {
        x -= px;
        y -= py;

        float rx1 = MathF.FusedMultiplyAdd(x, sin, -y * cos);
        float ry1 = MathF.FusedMultiplyAdd(x, cos, +y * sin);

        return new(rx1, ry1);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static (float rx1, float ry1) RotateVertexBack(
        float x, float y,
        float sin, float cos,
        float px, float py)
    {
        float rx1 = px + MathF.FusedMultiplyAdd(y, cos, x * sin);
        float ry1 = py + MathF.FusedMultiplyAdd(y, sin, x * (-cos));

        return (rx1, ry1);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static (Vector<float> rx1, Vector<float> ry1) RotateVertexBack(
        Vector<float> x, Vector<float> y,
        Vector<float> psin, Vector<float> pcos,
        Vector<float> px, Vector<float> py)
    {
        Vector<float> rx = px + Vector.FusedMultiplyAdd(y, pcos, x * psin);
        Vector<float> ry = py + Vector.FusedMultiplyAdd(y, psin, x * (-pcos));

        return (rx, ry);
    }

    // AI Assisted: does a ray from the point towards +X cross the edge. An odd number of crossings means inside.
    private static bool CrossesRay(Vector2 a, Vector2 b, Vector2 point)
    {
        if (!(MathF.Min(a.Y, b.Y) <= point.Y && point.Y < MathF.Max(a.Y, b.Y) && point.X <= MathF.Max(a.X, b.X)))
        {
            return false;
        }

        // the range check above excludes horizontal edges
        return a.X == b.X || point.X <= (point.Y - a.Y) * (b.X - a.X) / (b.Y - a.Y) + a.X;
    }

    public static bool IsPointInPolygon(scoped ReadOnlySpan<LineDefinition> lines, Vector2 point)
    {
        bool inside = false;

        for (int i = 0; i < lines.Length; i++)
        {
            LineDefinition wall = lines[i];

            inside ^= CrossesRay(wall.PointA, wall.PointB, point);
        }

        return inside;
    }

    public static bool IsPointInPolygon(scoped ReadOnlySpan<RenderableWall> walls, Vector2 point)
    {
        bool inside = false;

        for (int i = 0; i < walls.Length; i++)
        {
            RenderableWall wall = walls[i];

            inside ^= CrossesRay(wall.PointA, wall.PointB, point);
        }

        return inside;
    }

    // AI Assisted
    public static bool DoSegmentsIntersect(Vector2 p1, Vector2 p2, Vector2 p3, Vector2 p4)
    {
        float d1 = Cross(p4 - p3, p1 - p3);
        float d2 = Cross(p4 - p3, p2 - p3);
        float d3 = Cross(p2 - p1, p3 - p1);
        float d4 = Cross(p2 - p1, p4 - p1);

        if (((d1 > 0f && d2 < 0f) || (d1 < 0f && d2 > 0f))
            && ((d3 > 0f && d4 < 0f) || (d3 < 0f && d4 > 0f)))
        {
            return true;
        }

        if (d1 == 0f && OnSegment(p3, p4, p1))
        {
            return true;
        }

        if (d2 == 0f && OnSegment(p3, p4, p2))
        {
            return true;
        }

        if (d3 == 0f && OnSegment(p1, p2, p3))
        {
            return true;
        }

        if (d4 == 0f && OnSegment(p1, p2, p4))
        {
            return true;
        }

        return false;

        static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

        static bool OnSegment(Vector2 p, Vector2 q, Vector2 r)
        {
            return MathF.Min(p.X, q.X) <= r.X && r.X <= MathF.Max(p.X, q.X)
                && MathF.Min(p.Y, q.Y) <= r.Y && r.Y <= MathF.Max(p.Y, q.Y);
        }
    }

    public static bool IsPointInPolygon(RenderableFloorSprite sprite, Vector2 point)
    {
        bool inside = false;

        ReadOnlySpan<(Vector2 PointA, Vector2 PointB)> sides = [
            (sprite.PointA, sprite.PointB),
            (sprite.PointB, sprite.PointD),
            (sprite.PointD, sprite.PointC),
            (sprite.PointC, sprite.PointA),
        ];

        for (int i = 0; i < sides.Length; i++)
        {
            (Vector2 pointA, Vector2 pointB) = sides[i];

            inside ^= CrossesRay(pointA, pointB, point);
        }

        return inside;
    }
}
