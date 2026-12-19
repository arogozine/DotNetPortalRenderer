using SoftwareRendererModels;
using System.Numerics;

namespace RenderingEngine.Engine
{
    /// <summary>
    /// AI Assisted: Build's "wallfront" side of line test, in camera space (camera at the origin)
    /// </summary>
    internal static class WallComparer
    {
        // AI Assisted: in map units. Camera rotation moves a point that lies on a line slightly off it
        private const float OnLineDistance = 1f / 64f;

        /// <returns>Negative if x is in front, positive if y is in front, zero if collinear or crossing</returns>
        public static int Compare(RenderableWall x, RenderableWall y)
        {
            // does y lie wholly on one side of x's line?
            if (TryGetSide(x, y, out bool yOnCameraSide))
            {
                return yOnCameraSide ? 1 : -1;
            }

            // does x lie wholly on one side of y's line?
            if (TryGetSide(y, x, out bool xOnCameraSide))
            {
                return xOnCameraSide ? -1 : 1;
            }

            return 0;
        }

        private static bool TryGetSide(RenderableWall line, RenderableWall wall, out bool onCameraSide)
        {
            Vector2 origin = line.R1;
            Vector2 direction = line.R2 - origin;

            // AI Assisted: a cross product is the distance from the line scaled by the line's length
            float onLine = OnLineDistance * OnLineDistance * direction.LengthSquared();
            float sideA = SnapToLine(Cross(direction, wall.R1 - origin), onLine);
            float sideB = SnapToLine(Cross(direction, wall.R2 - origin), onLine);

            // a point on the line takes the side of the other point
            if (sideA == 0f)
            {
                sideA = sideB;
            }

            if (sideB == 0f)
            {
                sideB = sideA;
            }

            if (sideA == 0f || (sideA < 0f) != (sideB < 0f))
            {
                onCameraSide = false;
                return false;
            }

            onCameraSide = (Cross(direction, -origin) < 0f) == (sideA < 0f);
            return true;
        }

        // AI Assisted
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float SnapToLine(float side, float onLineSquared) => side * side <= onLineSquared ? 0f : side;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
    }
}
