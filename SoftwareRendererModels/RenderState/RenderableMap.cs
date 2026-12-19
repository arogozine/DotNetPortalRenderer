using System.Diagnostics;

namespace SoftwareRendererModels.RenderState;

[DebuggerDisplay("Sectors = {Sectors.Length}, Sprites = {Sprites.Length}")]
public sealed record RenderableMap(RenderableSector[] Sectors, RenderableSprite[] Sprites);
