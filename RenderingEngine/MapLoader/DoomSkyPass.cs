using RenderingEngine.Engine;
using SoftwareRendererModels;

namespace RenderingEngine.MapLoader;

[SkipLocalsInit]
internal static class DoomSkyPass
{
    internal static void DetermineSkybox(List<MapSector> sectors, string mapName)
    {
        var defaultTexture = new GameTextureInfo
        {
            Texture = TextureCache.GetTexture((string?)null),
            Alpha = 0f,
            RenderingOptions = TextureRenderingOptions.None,
            XOffset = 0,
            XScale = null,
            YOffset = 0,
            YScale = null,
            Palette = 0
        };

        // This seems to be hard coded,
        // https://doomwiki.org/wiki/Sky
        _ = int.TryParse(mapName.ToUpperInvariant().Replace("MAP", string.Empty), out int mapNumber);
        string skyTexture = mapNumber <= 11 ? "SKY1" : mapNumber <= 20 ? "SKY2" : "SKY3";

        const string placeholderSkyTextureName = "F_SKY";

        foreach (MapSector sector in sectors)
        {
            bool hasSkyBox = sector.CeilingTexture.Name.StartsWith(placeholderSkyTextureName, StringComparison.OrdinalIgnoreCase);
            bool hasFloorBox = sector.FloorTexture.Name.StartsWith(placeholderSkyTextureName, StringComparison.OrdinalIgnoreCase);

            if (hasSkyBox)
            {
                sector.CeilingTexture.Texture = TextureCache.GetTexture(skyTexture);
                sector.CeilingTexture.RenderingOptions |= TextureRenderingOptions.Skybox;
            }

            if (hasFloorBox)
            {
                sector.FloorTexture.Texture = TextureCache.GetTexture(skyTexture);
                sector.FloorTexture.RenderingOptions |= TextureRenderingOptions.Skybox;
            }
        }

        foreach (MapSector sector in sectors)
        {
            bool hasSkyBox = sector.CeilingTexture.RenderingOptions.HasFlag(TextureRenderingOptions.Skybox);

            if (!hasSkyBox)
            {
                continue;
            }

            sector.CeilingShade = byte.MaxValue;

            foreach (Line wall in sector.Walls)
            {
                if (wall.SectorTo is { } sectorId)
                {
                    MapSector neightbor = sectors[sectorId];

                    if (neightbor.CeilingTexture.RenderingOptions.HasFlag(TextureRenderingOptions.Skybox))
                    {
                        wall.UpperTexture = new GameTextureInfo
                        {
                            Texture = TextureCache.GetTexture(skyTexture),
                            Alpha = 0f,
                            XOffset = 0,
                            XScale = null,
                            YOffset = 0,
                            YScale = null,
                            RenderingOptions = TextureRenderingOptions.Skybox,
                            Palette = 0,
                        };
                        wall.UpperShade = byte.MaxValue;
                    }
                    else
                    {
                        wall.UpperTexture ??= new GameTextureInfo
                        {
                            Texture = TextureCache.GetTexture(skyTexture),
                            RenderingOptions = TextureRenderingOptions.Skybox,
                            Alpha = 0f,
                            XOffset = 0,
                            XScale = null,
                            YOffset = 0,
                            YScale = null,
                            Palette = 0,
                        };
                        wall.UpperShade = byte.MaxValue;
                    }
                }
                else
                {
                    wall.MiddleTexture ??= new GameTextureInfo
                    {
                        Texture = TextureCache.GetTexture(skyTexture),
                        RenderingOptions = TextureRenderingOptions.Skybox,
                        Alpha = 0f,
                        XOffset = 0,
                        XScale = null,
                        YOffset = 0,
                        YScale = null,
                        Palette = 0
                    };
                    wall.UpperShade = byte.MaxValue;
                }
            }
        }


        foreach (MapSector sector in sectors)
        {
            foreach (Line wall in sector.Walls)
            {
                wall.UpperTexture ??= defaultTexture;
                if (wall.SectorTo is null)
                    wall.MiddleTexture ??= defaultTexture;
                wall.LowerTexture ??= defaultTexture;
            }
        }
    }
}
