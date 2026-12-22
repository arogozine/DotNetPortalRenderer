using System.Numerics;

namespace RenderingEngine.Rendering.Sprites;

// AI Assisted
/// <summary>
/// decides which of two sprites has to be drawn first, by the side of a plane each one is on.
/// -1: the first is drawn first, 1: the second is drawn first, 0: neither has to be.
/// </summary>
internal static class SpriteOcclusion
{
    // in map units. Sprites closer than this to a plane are on it
    private const float Epsilon = 1e-2f;

    public static int Order(in SpriteOrderKey a, in SpriteOrderKey b)
    {
        if (a.IsFlat)
        {
            return OrderByPlane(a.Bottom, in b);
        }

        if (b.IsFlat)
        {
            return -OrderByPlane(b.Bottom, in a);
        }

        int order = OrderByLine(in a, in b);

        return order != 0 ? order : -OrderByLine(in b, in a);
    }

    // a floor sprite against any other sprite: what is on the eye's side of its plane covers it
    private static int OrderByPlane(float plane, in SpriteOrderKey other)
    {
        bool above = other.Bottom >= plane - Epsilon;
        bool below = other.Top <= plane + Epsilon;

        // on the plane, or through it
        if (above == below)
        {
            return 0;
        }

        bool onEyeSide = plane < 0f ? above : below;

        return onEyeSide ? -1 : 1;
    }

    // two upright sprites: whether the other one is wholly in front of, or behind, the line of the first
    private static int OrderByLine(in SpriteOrderKey line, in SpriteOrderKey other)
    {
        Vector2 direction = line.B - line.A;
        float tolerance = Epsilon * direction.Length();

        float eye = Cross(direction, -line.A);

        // seen edge on
        if (MathF.Abs(eye) <= tolerance)
        {
            return 0;
        }

        float sideA = Cross(direction, other.A - line.A);
        float sideB = Cross(direction, other.B - line.A);

        // positive is the side of the eye
        if (eye < 0f)
        {
            (sideA, sideB) = (-sideA, -sideB);
        }

        float min = MathF.Min(sideA, sideB);
        float max = MathF.Max(sideA, sideB);

        if (min >= -tolerance && max > tolerance)
        {
            return -1;
        }

        if (max <= tolerance && min < -tolerance)
        {
            return 1;
        }

        return 0;

        static float Cross(Vector2 u, Vector2 v) => u.X * v.Y - u.Y * v.X;
    }
}
