using System.Numerics;

namespace RenderingEngine.Rendering.Mirrors;

// AI Assisted
/// <summary>
/// how a mirrored copy of a sector relates to the real sector it was made from
/// </summary>
internal sealed class MirrorInfo
{
    /// <summary>
    /// Id of the mirrored view the copy belongs to
    /// </summary>
    public required int ViewId { get; init; }

    /// <summary>
    /// Moves the copy's coordinates back into the real sector's coordinates, where its floor and ceiling textures are laid out
    /// </summary>
    public required Matrix3x2 InverseTransform { get; init; }
}
