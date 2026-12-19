using System.Diagnostics;

namespace SoftwareRendererModels.FixedState;

[DebuggerDisplay("Sectors = {Sectors.Count}, Sprites = {Sprites.Length}")]
public sealed class MapDefinition
{
    public required PlayerStartDefinition Player { get; init; }
    public required List<SectorDefinition> Sectors { get; init; }
    public required SpriteDefinition[] Sprites { get; init; }
}
