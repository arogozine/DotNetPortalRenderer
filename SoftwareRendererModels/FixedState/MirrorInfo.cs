using System.Numerics;

namespace SoftwareRendererModels.FixedState;

// AI Assisted
/// <summary>
/// what a mirrored copy of a sector remembers about the real sector it was copied from
/// </summary>
public sealed class MirrorInfo
{
    /// <summary>
    /// Id of the real sector the copy was made from
    /// </summary>
    public required int SourceSectorId { get; init; }

    /// <summary>
    /// Id of the mirrored view the copy belongs to
    /// </summary>
    public required int ViewId { get; init; }

    /// <summary>
    /// Moves the copy's coordinates back into the real sector's coordinates, where its floor and ceiling textures are laid out
    /// </summary>
    public required Matrix3x2 InverseTransform { get; init; }
}
