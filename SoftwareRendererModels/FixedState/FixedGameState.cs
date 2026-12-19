using System.Diagnostics;

namespace SoftwareRendererModels.FixedState;

[DebuggerDisplay("ResourceType = {ResourceType}")]
public sealed record FixedGameState(MapDefinition Map, GameResourceType ResourceType, AssetStore Assets);
