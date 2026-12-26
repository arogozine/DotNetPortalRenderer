using SoftwareRendererModels.Geometry;
using System.Numerics;

namespace RenderingEngine.Geometry;

/// <summary>
/// the vectorized counterparts of <see cref="SoftwareRendererModels.Geometry.Geometry2D"/>.
/// AI Assisted.
/// </summary>
internal static class VectorGeometry
{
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
}
