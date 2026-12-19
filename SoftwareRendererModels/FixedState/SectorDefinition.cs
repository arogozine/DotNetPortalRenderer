using System.Diagnostics;
using System.Numerics;

namespace SoftwareRendererModels.FixedState;

[DebuggerDisplay("Id = {Id}")]
public sealed class SectorDefinition
{
    public required int Id { get; init; }
    public required MapSectorSettings Settings { get; init; }
    public List<LineDefinition> Walls { get; } = [];
    public required int Floor { get; init; }
    public required int Ceiling { get; init; }
    public required GameTextureInfo FloorTexture { get; init; }
    public required GameTextureInfo CeilingTexture { get; init; }
    public required short FloorShade { get; init; }
    public required short CeilingShade { get; init; }
    public float? RotationCeiling { get; init; }
    public float? RotationFloor { get; init; }
    public float? CeilingSlope { get; init; }
    public float? FloorSlope { get; init; }

    /// <summary>
    /// AI Assisted: set when this sector is a mirrored copy of a real sector. Null for real sectors.
    /// </summary>
    public MirrorInfo? Mirror { get; init; }

    /// <summary>
    /// AI Assisted: id of the mirrored view the sector belongs to. 0 for the real map.
    /// </summary>
    public int MirrorViewId => Mirror?.ViewId ?? 0;

    /// <summary>
    /// AI Assisted: the point floor and ceiling textures are aligned to, in the coordinates of the real sector.
    /// Null means the start of the first wall.
    /// </summary>
    public Vector2? FlatAlignPoint { get; init; }
}
