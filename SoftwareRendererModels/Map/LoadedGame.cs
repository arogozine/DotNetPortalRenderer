using SoftwareRendererModels.Assets;
using System.Diagnostics;

namespace SoftwareRendererModels.Map;

/// <summary>
/// what a loader hands over to a session
/// </summary>
[DebuggerDisplay("ResourceType = {ResourceType}")]
public sealed record LoadedGame(MapData Map, GameResourceType ResourceType, AssetStore Assets);
