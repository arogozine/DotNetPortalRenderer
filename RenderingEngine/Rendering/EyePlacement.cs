using RenderingEngine.Snapshot;
using SoftwareRendererModels.RenderState;
using System.Numerics;

namespace RenderingEngine.Rendering;

/// <summary>
/// Keeps the eye a small distance off the walls of its sector. Standing on a wall or a portal puts that wall
/// at depth zero, where it cannot be projected.
/// AI Assisted.
/// </summary>
internal static class EyePlacement
{
    // in map units. Far too small to see
    internal const float MinDistance = 0.05f;

    // below this two walls are taken to be parallel
    private const float ParallelEpsilon = 1e-3f;

    /// <returns>the eye moved off the walls. <paramref name="eye"/> stays as it is.</returns>
    public static Eye KeepOffWalls(in Eye eye, ReadOnlySpan<RenderableSector> sectors)
    {
        Vector2 position = new(eye.X, eye.Y);
        bool pushed = false;
        Vector2 pushedFrom = default;
        Vector2 pushedInward = default;

        foreach (RenderableWall wall in sectors[eye.Sector].Walls)
        {
            Vector2 a = wall.PointA;
            Vector2 along = wall.PointB - a;
            float lengthSquared = along.LengthSquared();

            if (lengthSquared == 0f)
            {
                continue;
            }

            float nearest = Math.Clamp(Vector2.Dot(position - a, along) / lengthSquared, 0f, 1f);

            if (Vector2.DistanceSquared(position, a + along * nearest) >= MinDistance * MinDistance)
            {
                continue;
            }

            // walls run clockwise around their sector, so this side is the inside
            Vector2 inward = Vector2.Normalize(new Vector2(along.Y, -along.X));

            position += inward * (MinDistance - Vector2.Dot(position - a, inward));

            // in a sharp corner that goes back through the wall before, so slide along this wall until clear of both
            if (pushed)
            {
                float clearance = Vector2.Dot(position - pushedFrom, pushedInward);
                Vector2 direction = new(-inward.Y, inward.X);
                float approach = Vector2.Dot(direction, pushedInward);

                if (clearance < MinDistance && MathF.Abs(approach) > ParallelEpsilon)
                {
                    position += direction * ((MinDistance - clearance) / approach);
                }
            }

            pushed = true;
            pushedFrom = a;
            pushedInward = inward;
        }

        return eye with { X = position.X, Y = position.Y };
    }
}
