using System.Numerics;

namespace RenderingEngine.Geometry;

// AI Assisted
internal static class MathFormulas
{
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

        const float twoPi = 2 * MathF.PI;
        Vector<float> twoPiVec = Vector.Create(twoPi);
        Vector<float> oneOverTwoPiV = Vector.Create(1f / twoPi);

        // angle mod twoPi, floored so the result is always in [0, twoPi)
        Vector<float> quotient = angles * oneOverTwoPiV;
        Vector<float> flooredQuotient = Vector.Floor(quotient);
        Vector<float> result = angles - twoPiVec * flooredQuotient;

        return result;
    }
}
