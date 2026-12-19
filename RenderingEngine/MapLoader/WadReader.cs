using DoomAssetLoader;
using DoomAssetLoader.Wad;
using RenderingEngine.Engine;
using SoftwareRendererModels;
using SoftwareRendererModels.FixedState;

namespace RenderingEngine.MapLoader;

[SkipLocalsInit]
internal static class WadReader
{
    public static WadFile LoadWad(string path,
        bool loadMaps = false,
        bool loadTextures = false,
        bool loadOther = false,
        string? mapName = null)
    {
        var loader = new WadLoader(path)
        {
            LoadMaps = loadMaps,
            LoadTextures = loadTextures,
            LoadOther = loadOther,
            MapToLoad = mapName
        };

        return loader.LoadWad();
    }

    public static MapDefinition LoadDoomMap(WadFile wad, string mapName, AssetStore assets)
    {
        if (wad.GetMapLump(mapName, LumpType.TextMap) is { } textMap)
        {
            return UdmfMapConverter.ExtractDoomMap(wad, textMap, mapName, assets);
        }
        else
        {
            return DoomMapConverter.ExtractDoomMap(wad, mapName, assets);
        }
    }

    public static WadFile ExtractAllTextures(string path, AssetStore assets)
    {
        var loader = new WadLoader(path)
        {
            LoadTextures = true
        };

        WadFile wad = loader.LoadWad();
        ExtractAllTextures(wad, assets);
        return wad;
    }

    public static void ExtractAllTextures(WadFile wad, AssetStore assets)
    {
        Dictionary<string, DoomTextureImporter.TextureInfo> floorTextures = DoomTextureImporter.ExtractFloorTextures(wad);
        Dictionary<string, DoomTextureImporter.TextureInfo> textures = DoomTextureImporter.ExtractTextures(wad);
        Dictionary<string, DoomTextureImporter.TextureInfo> sprites = DoomTextureImporter.ExtractSprites(wad);

        foreach ((string name, var info) in floorTextures)
        {
            assets.Add(name, new DoomTexture(name, info.Width, info.Height, info.Data));
        }

        foreach ((string name, var info) in textures)
        {
            assets.Add(name, new DoomTexture(name, info.Width, info.Height, info.Data));
        }

        foreach ((string name, var info) in sprites)
        {
            assets.Add(name, new DoomTexture(name, info.Width, info.Height, info.Data));
        }

        DoomTextureImporter.ExtractAllPalettes(wad, assets);
    }
}
