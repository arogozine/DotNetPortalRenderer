using System.Numerics;

namespace RenderingEngine.Rendering.Mirrors;

// AI Assisted
/// <summary>
/// a mirrored view of the map. The sectors seen through a mirror are copies of the real sectors
/// whose geometry is moved by <see cref="Transform"/>. Looking into a mirror from a mirrored view creates a child view
/// whose transform composes the reflections, which is what allows mirrors inside mirrors.
/// </summary>
[DebuggerDisplay("Id = {Id}, Reflections = {ReflectionCount}, Flipped = {Flipped}")]
internal sealed class MirrorView
{
    public MirrorView(int id, MirrorView? parent, Matrix3x2 transform)
    {
        Id = id;
        Parent = parent;
        ReflectionCount = (parent?.ReflectionCount ?? 0) + 1;
        Transform = transform;

        bool inverted = Matrix3x2.Invert(transform, out Matrix3x2 inverse);
        Debug.Assert(inverted);
        InverseTransform = inverse;
    }

    public int Id { get; }

    /// <summary>the view the mirror is seen from, null when it is the real view</summary>
    public MirrorView? Parent { get; }

    public int ReflectionCount { get; }

    /// <summary>
    /// Moves real map coordinates into this view
    /// </summary>
    public Matrix3x2 Transform { get; }

    /// <summary>
    /// Moves view coordinates back into real map coordinates
    /// </summary>
    public Matrix3x2 InverseTransform { get; }

    /// <summary>
    /// True when an odd number of reflections reverses the winding of walls
    /// </summary>
    public bool Flipped => (ReflectionCount & 1) != 0;

    /// <summary>
    /// Reflection about the line through <paramref name="a"/> and <paramref name="b"/>, applied after <paramref name="parentTransform"/>
    /// </summary>
    /// <param name="a">Start of the mirror line, in the coordinates of the view it is seen from</param>
    /// <param name="b">End of the mirror line, in the coordinates of the view it is seen from</param>
    /// <param name="parentTransform">Transform of the view the mirror is seen from (identity for the real view)</param>
    public static Matrix3x2 CreateReflection(Vector2 a, Vector2 b, Matrix3x2 parentTransform)
    {
        Vector2 direction = Vector2.Normalize(b - a);

        float xx = direction.X * direction.X;
        float yy = direction.Y * direction.Y;
        float xy = direction.X * direction.Y;

        // linear part 2dd^T - I, then the translation that keeps the point a fixed
        Matrix3x2 reflection = new(
            2f * xx - 1f, 2f * xy,
            2f * xy, 2f * yy - 1f,
            0f, 0f);

        Vector2 moved = Vector2.Transform(a, reflection);
        reflection.Translation = a - moved;

        return parentTransform * reflection;
    }
}
