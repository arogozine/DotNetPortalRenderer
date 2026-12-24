using System.Numerics;

namespace RenderingEngine.Rendering.Sprites;

// AI Assisted
/// <summary>
/// decides which of two sprites has to be drawn first, by the side of a plane each one is on.
/// Two upright sprites are compared only where both can be seen along the same rays.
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

        // whole sprites first: what is true of them is true of any part, and most pairs need no clipping
        int order = OrderByLines(in a, a.A, a.B, in b, b.A, b.B);

        if (order != 0)
        {
            return order;
        }

        Vector2 a1 = a.A, a2 = a.B, b1 = b.A, b2 = b.B;

        return TryClipToSharedRays(ref a1, ref a2, ref b1, ref b2, out _)
            ? OrderByLines(in a, a1, a2, in b, b1, b2)
            : 0;

        static int OrderByLines(in SpriteOrderKey a, Vector2 a1, Vector2 a2, in SpriteOrderKey b, Vector2 b1, Vector2 b2)
        {
            int order = OrderByLine(in a, b1, b2);

            return order != 0 ? order : -OrderByLine(in b, a1, a2);
        }
    }

    /// <summary>
    /// for upright sprites that <see cref="Order"/> cannot separate, usually because they cross:
    /// the one that is farther in the middle of the rays they share is drawn first
    /// </summary>
    public static int OrderByDepth(in SpriteOrderKey a, in SpriteOrderKey b)
    {
        Vector2 a1 = a.A, a2 = a.B, b1 = b.A, b2 = b.B;

        if (a.IsFlat || b.IsFlat || !TryClipToSharedRays(ref a1, ref a2, ref b1, ref b2, out float ray))
        {
            return 0;
        }

        // NaN, for a sprite seen edge on, fails both comparisons
        float difference = DepthAt(in a, ray) - DepthAt(in b, ray);

        return difference > Epsilon ? -1 : difference < -Epsilon ? 1 : 0;

        static float DepthAt(in SpriteOrderKey key, float ray)
        {
            Vector2 direction = key.B - key.A;
            float denominator = direction.X - ray * direction.Y;

            return MathF.Abs(denominator) <= Epsilon
                ? float.NaN
                : key.A.Y + direction.Y * (ray * key.A.Y - key.A.X) / denominator;
        }
    }

    // a ray is x / depth. Cuts both segments down to the rays of the view that pass through both
    private static bool TryClipToSharedRays(ref Vector2 a1, ref Vector2 a2, ref Vector2 b1, ref Vector2 b2, out float middle)
    {
        middle = 0f;
        Vector2 c1 = a1, c2 = a2, d1 = b1, d2 = b2;

        if (!TryClip(ref c1, ref c2, -EngineConstants.CameraPlaneX, EngineConstants.CameraPlaneX) ||
            !TryClip(ref d1, ref d2, -EngineConstants.CameraPlaneX, EngineConstants.CameraPlaneX))
        {
            return false;
        }

        (float cFrom, float cTo) = Rays(c1, c2);
        (float dFrom, float dTo) = Rays(d1, d2);

        float from = MathF.Max(cFrom, dFrom);
        float to = MathF.Min(cTo, dTo);

        if (from >= to || !TryClip(ref c1, ref c2, from, to) || !TryClip(ref d1, ref d2, from, to))
        {
            return false;
        }

        (a1, a2, b1, b2) = (c1, c2, d1, d2);
        middle = (from + to) / 2f;

        return true;

        static (float From, float To) Rays(Vector2 p, Vector2 q)
        {
            float first = p.X / MathF.Max(p.Y, Epsilon);
            float second = q.X / MathF.Max(q.Y, Epsilon);

            return (MathF.Min(first, second), MathF.Max(first, second));
        }

        static bool TryClip(ref Vector2 p, ref Vector2 q, float from, float to) =>
            TryClipSide(ref p, ref q, p.X - from * p.Y, q.X - from * q.Y) &&
            TryClipSide(ref p, ref q, to * p.Y - p.X, to * q.Y - q.X);

        // keeps the part on the positive side
        static bool TryClipSide(ref Vector2 p, ref Vector2 q, float sideP, float sideQ)
        {
            if (sideP < 0f && sideQ < 0f)
            {
                return false;
            }

            if (sideP < 0f)
            {
                p = Vector2.Lerp(p, q, sideP / (sideP - sideQ));
            }
            else if (sideQ < 0f)
            {
                q = Vector2.Lerp(q, p, sideQ / (sideQ - sideP));
            }

            return true;
        }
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
    private static int OrderByLine(in SpriteOrderKey line, Vector2 otherA, Vector2 otherB)
    {
        Vector2 direction = line.B - line.A;
        float tolerance = Epsilon * direction.Length();

        float eye = Vector2.Cross(direction, -line.A);

        // seen edge on
        if (MathF.Abs(eye) <= tolerance)
        {
            return 0;
        }

        float sideA = Vector2.Cross(direction, otherA - line.A);
        float sideB = Vector2.Cross(direction, otherB - line.A);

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
    }
}
