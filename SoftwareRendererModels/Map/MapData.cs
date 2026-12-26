using System.Diagnostics;

namespace SoftwareRendererModels.Map;

/// <summary>
/// a loaded level, which never changes. The values that can change while playing are only here as what they start with.
/// AI Assisted
/// </summary>
[DebuggerDisplay("Sectors = {Sectors.Length}, Sprites = {InitialSprites.Length}")]
public sealed class MapData
{
    public required PlayerStartDefinition Player { get; init; }
    public required MapSector[] Sectors { get; init; }

    /// <summary>by <see cref="MapSector.StateId"/></summary>
    public required SectorState[] InitialSectors { get; init; }

    public required SpriteState[] InitialSprites { get; init; }
}
