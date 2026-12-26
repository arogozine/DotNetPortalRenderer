using BuildAssetLoader;
using BuildAssetLoader.Texture;
using DoomAssetLoader.Wad;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using Loading.Build;
using Loading.Doom;

namespace Loading;

// AI Assisted
public static class GameLoader
{
    internal static MapData LoadDoomEngineMap(string mapName, string iwad, string? pwad, AssetStore assets)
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

    internal static MapData LoadBuildEngineMap(string mapName, string rootPath, AssetStore assets)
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

    public static LoadedGame Load(Arguments arguments)
    {
        GameResourceType gameResourceType;
        MapData map;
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
