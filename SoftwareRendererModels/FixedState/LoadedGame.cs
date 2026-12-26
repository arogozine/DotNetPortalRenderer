using System.Diagnostics;

namespace SoftwareRendererModels.FixedState;

/// <summary>
/// what a loader hands over to a session
/// </summary>
[DebuggerDisplay("ResourceType = {ResourceType}")]
public sealed record LoadedGame(MapDefinition Map, GameResourceType ResourceType, AssetStore Assets);
