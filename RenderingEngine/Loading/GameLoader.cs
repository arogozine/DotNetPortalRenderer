using SoftwareRendererModels;
using BuildAssetLoader;
using BuildAssetLoader.Texture;
using DoomAssetLoader.Wad;
using SoftwareRendererModels.FixedState;
using RenderingEngine.Loading.Build;
using RenderingEngine.Loading.Doom;

namespace RenderingEngine.Loading;

// AI Assisted
internal static class GameLoader
{
    internal static MapDefinition LoadDoomEngineMap(string mapName, string iwad, string? pwad, AssetStore assets)
    {
        WadFile wadFile = WadReader.LoadWad(iwad, loadMaps: pwad is null, loadTextures: true, mapName: mapName);
        WadReader.ExtractAllTextures(wadFile, assets);

        if (pwad is not null)
        {
            WadFile wadFile2 = WadReader.LoadWad(pwad, loadMaps: true, loadTextures: true, mapName: mapName);
            _ = wadFile2.LoadRequired(wadFile);
            WadReader.ExtractAllTextures(wadFile2, assets);

            return WadReader.LoadDoomMap(wadFile2, mapName, assets);

        }
        else
        {
            return WadReader.LoadDoomMap(wadFile, mapName, assets);
        }
    }

    internal static MapDefinition LoadBuildEngineMap(string mapName, string rootPath, AssetStore assets)
    {
        string grpPath = Path.Combine(rootPath, "DUKE3D.GRP");
        GrpFile grp = BuildFileLoader.LoadGrpFile(grpPath);

        string defsConPath = Path.Combine(rootPath, "DEFS.CON");
        string gameConPath = Path.Combine(rootPath, "GAME.CON");

        PaletteFile pal = LoadPaletteFile();
        LookupFile lookups = LoadLookupFile();

        GrpReader.ExtractAllTextures(grp, pal, lookups, assets);

        Dictionary<int, ConAnimationImporter.SpriteAnimationInfo> spriteToAngleFrames = ConAnimationImporter.ExtractSpriteAngleInfo(defsConPath, gameConPath, assets);

        return GrpReader.LoadBuildMap(grp, mapName, spriteToAngleFrames, assets);

        LookupFile LoadLookupFile()
        {
            string lookupPath = Path.Combine(rootPath, "LOOKUP.DAT");

            if (File.Exists(lookupPath))
            {
                return BuildFileLoader.LoadLookupFile(lookupPath);
            }
            else
            {
                byte[] lookupFile = grp.Files["LOOKUP.DAT"];
                return BuildFileLoader.LoadLookupFile(lookupFile);
            }
        }

        PaletteFile LoadPaletteFile()
        {
            string palettePath = Path.Combine(rootPath, "PALETTE.DAT");
            return BuildFileLoader.LoadPalFile(palettePath);
        }
    }

    internal static FixedGameState LoadFixedGameState(Arguments arguments)
    {
        GameResourceType gameResourceType;
        MapDefinition map;
        var assets = new AssetStore();

        if (arguments.IWad is not null)
        {
            map = LoadDoomEngineMap(arguments.Map, arguments.IWad, arguments.PWad, assets);
            gameResourceType = GameResourceType.Doom;
        }
        else
        {
            map = LoadBuildEngineMap(arguments.Map, arguments.DukePath!, assets);
            gameResourceType = GameResourceType.DukeNukem;
        }

        return new(map, gameResourceType, assets);
    }
}
