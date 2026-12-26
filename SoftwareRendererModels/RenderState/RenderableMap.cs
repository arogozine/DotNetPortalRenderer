using SoftwareRendererModels.FixedState;
using System.Diagnostics;

namespace SoftwareRendererModels.RenderState;

[DebuggerDisplay("Sectors = {Sectors.Length}, Sprites = {Sprites.Length}")]
public sealed record RenderableMap(RenderableSector[] Sectors, RenderableSprite[] Sprites)
{
    public static RenderableMap Create(MapDefinition map) => new(CreateSectors(map.Sectors), CreateSprites(map.Sprites));

    // wall indices are numbered per map
    internal static RenderableSector[] CreateSectors(List<SectorDefinition> definitions)
    {
        int wallCount = 0;
        Func<int> nextWallIndex = () => wallCount++;

        RenderableSector[] sectors = new RenderableSector[definitions.Count];

        for (int i = 0; i < sectors.Length; i++)
        {
            sectors[i] = RenderableSector.Create(definitions[i], nextWallIndex);
        }

        return sectors;
    }

    internal static RenderableSprite[] CreateSprites(ReadOnlySpan<SpriteDefinition> definitions)
    {
        RenderableSprite[] sprites = new RenderableSprite[definitions.Length];

        for (int i = 0; i < sprites.Length; i++)
        {
            sprites[i] = RenderableSprite.Create(definitions[i], i);
        }

        return sprites;
    }
}
