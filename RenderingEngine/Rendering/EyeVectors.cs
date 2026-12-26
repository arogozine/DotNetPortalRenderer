using System.Numerics;
using RenderingEngine.Snapshot;

namespace RenderingEngine.Rendering;

/// <summary>
/// the eye with each value repeated in every lane.
/// AI Assisted
/// </summary>
internal readonly struct EyeVectors
{
    public readonly Vector<float> X;
    public readonly Vector<float> Y;
    public readonly Vector<float> Z;
    public readonly Vector<float> Sin;
    public readonly Vector<float> Cos;

    public EyeVectors(in Eye eye)
    {
        X = Vector.Create(eye.X);
        Y = Vector.Create(eye.Y);
        Z = Vector.Create(eye.Z);
        Sin = Vector.Create(eye.Sin);
        Cos = Vector.Create(eye.Cos);
    }
}
