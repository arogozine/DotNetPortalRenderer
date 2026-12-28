using System.Numerics;
using System.Runtime.Intrinsics;
using RenderingEngine.Geometry;

namespace RenderingEngine.Rendering.Pixels;

/// <summary>
/// The rows of a group of columns, one lane each.
/// AI Assisted
/// </summary>
internal static class LaneRows
{
    /// <returns>the first and last top and the first and last bottom: rows between max_t and min_b are shared by all columns</returns>
    public static (int min_t, int max_t, int min_b, int max_b) CalculateTopBottoms(Vector<int> from, Vector<int> to)
    {
        if (Vector<int>.Count == Vector256<int>.Count)
        {
            Vector256<int> fromV = from.AsVector256();
            Vector256<int> toV = to.AsVector256();

            (int min_t, int max_t) = MinMax.GetMinMaxValue(fromV);
            (int min_b, int max_b) = MinMax.GetMinMaxValue(toV);

            return (min_t, max_t, min_b, max_b);
        }
        else if (Vector<int>.Count == Vector128<int>.Count)
        {
            Vector128<int> fromV = from.AsVector128();
            Vector128<int> toV = to.AsVector128();

            (int min_t, int max_t) = MinMax.GetMinMaxValue(fromV);
            (int min_b, int max_b) = MinMax.GetMinMaxValue(toV);

            return (min_t, max_t, min_b, max_b);
        }
        else
        {
            int min_t = int.MaxValue, max_t = int.MinValue;
            int min_b = int.MaxValue, max_b = int.MinValue;

            // compute per-lane tops/bottoms
            for (int i = 0; i < Vector<int>.Count; i++)
            {
                int top = from[i];
                min_t = MinMax.Min(min_t, top);
                max_t = MinMax.Max(max_t, top);

                int bottom = to[i];
                min_b = MinMax.Min(min_b, bottom);
                max_b = MinMax.Max(max_b, bottom);
            }

            return (min_t, max_t, min_b, max_b);
        }
    }
}
