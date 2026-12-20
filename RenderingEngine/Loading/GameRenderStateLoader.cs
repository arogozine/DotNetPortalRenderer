using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.GameState;
using SoftwareRendererModels.RenderState;
using RenderingEngine.Simulation;

namespace RenderingEngine.Loading;

// AI Assisted
internal static class GameRenderStateLoader
{
    internal static RenderableMap GenerateRenderableMap(FixedGameState fixedGameState)
    {
        MapDefinition map = fixedGameState.Map;

        RenderableSprite[] sprites = ParseSprites(map.Sprites);
        RenderableSector[] sectors = ParseMapSectors(map.Sectors);

        // Doom doesn't assign sectors to its sprites
        // but this engine does need that information to function
        if (fixedGameState.ResourceType == GameResourceType.Doom)
        {
            AssignSectors(sprites, sectors);
        }

        return new(sectors, sprites);
    }

    // AI Assisted: sprites outside every sector get -1
    private static void AssignSectors(scoped ReadOnlySpan<RenderableSprite> sprites, scoped ReadOnlySpan<RenderableSector> sectors)
    {
        for (int j = 0; j < sprites.Length; j++)
        {
            RenderableSprite sprite = sprites[j];
            sprite.SectorId = SectorLocator.FindInnermost(sectors, sprite.Location) ?? -1;
        }
    }

    internal static PlayerState GeneratePlayerLocation(FixedGameState fixedGameState)
    {
        return ParsePlayerStart(fixedGameState.Map.Player);
    }

    internal static PlayerState ParsePlayerStart(PlayerStartDefinition playerLocation)
    {
        return new PlayerState
        {
            Angle = playerLocation.ViewAngle,
            Sector = playerLocation.Sector,
            Where = playerLocation.Where
        };
    }

    internal static RenderableSprite[] ParseSprites(ReadOnlySpan<SpriteDefinition> sprites)
    {
        RenderableSprite[] renderableSprites = new RenderableSprite[sprites.Length];

        for (int i = 0; i < sprites.Length; i++)
        {
            renderableSprites[i] = ParseSprite(sprites[i], i);
        }

        return renderableSprites;
    }

    internal static RenderableSprite ParseSprite(SpriteDefinition sprite, int index)
    {
        return sprite switch
        {
            WallSprite wallSprite => new RenderableWallSprite { Sprite = wallSprite, Index = index },
            FloorSprite floorSprite => new RenderableFloorSprite { Sprite = floorSprite, Index = index },
            _ => new RenderableBasicSprite
            {
                Sprite = sprite,
                Index = index
            },
        };
    }

    internal static RenderableSector[] ParseMapSectors(List<SectorDefinition> mapSectors)
    {
        RenderableSector[] renderableMapSectors = new RenderableSector[mapSectors.Count];

        for (int i = 0; i < mapSectors.Count; i++)
        {
            renderableMapSectors[i] = ParseMapSector(mapSectors[i]);
        }

        return renderableMapSectors;
    }

    // AI Assisted: map walls get unique indices, so no two map walls share a frame in any renderer
    private static int _nextMapWallIndex;

    internal static int NextMapWallIndex() => Interlocked.Increment(ref _nextMapWallIndex) - 1;

    internal static RenderableSector ParseMapSector(SectorDefinition x)
    {
        return ParseMapSector(x, NextMapWallIndex);
    }

    internal static RenderableSector ParseMapSector(SectorDefinition x, Func<int> nextWallIndex)
    {
        RenderableWall[] renderableWalls = new RenderableWall[x.Walls.Count];

        var sector = new RenderableSector
        {
            Definition = x,
            Walls = renderableWalls
        };

        for (int i = 0; i < x.Walls.Count; i++)
        {
            LineDefinition v = x.Walls[i];

            renderableWalls[i] = new RenderableWall
            {
                Sector = sector,
                Line = v,
                Index = nextWallIndex()
            };
        }

        return sector;
    }
}
