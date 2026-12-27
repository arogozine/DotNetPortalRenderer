using BuildAssetLoader;
using BuildAssetLoader.Map;
using BuildAssetLoader.Texture;
using Tooling;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;

namespace Loading.Build;

// AI Assisted
internal static class GrpReader
{
    public static MapData LoadBuildMap(GrpFile grp, string mapName, Dictionary<int, ConAnimationImporter.SpriteAnimationInfo> spriteToAngleFrames, AssetStore assets)
    {
        if (BuildFileParser.IsMapFileName(mapName))
        {
            return BuildMapConverter.ExtractBuildMap(BuildFileLoader.LoadMapFile(mapName), spriteToAngleFrames, assets);
        }

        var maps = BuildFileParser.ExtractMapFiles(grp);

        MapFile? map = maps.FirstOrDefault(x => x.MapName.Equals(mapName, StringComparison.InvariantCultureIgnoreCase));

        if (map is null)
        {
            AsyncLogger.Default.AddLog(LogSeverity.Error, $"Map '{mapName}' not found in GRP file");
            AsyncLogger.Default.Dispose();  // flushes the log before exiting
            Environment.Exit(1);
        }

        return BuildMapConverter.ExtractBuildMap(map, spriteToAngleFrames, assets);
    }

    public static void ExtractAllTextures(GrpFile grp, PaletteFile paletteFile, LookupFile lookupFile, AssetStore assets)
    {
        List<ArtFile> artFiles = BuildFileParser.ExtractArtFiles(grp);
        Dictionary<string, BuildTextureImporter.TextureInfo> textures = BuildTextureImporter.ExtractTextures(artFiles);

        ReadOnlySpan<BGRA> pal = BuildTextureImporter.ToBGRA(MemoryMarshal.Cast<byte, RGB>(paletteFile.Palette));

        // Shades for Palette 0
        for (int i = 0; i < paletteFile.PalLookups.Length; i++)
        {
            ReadOnlySpan<byte> lookup = paletteFile.PalLookups[i];

            BGRA[] palette = new BGRA[lookup.Length];

            for (int j = 0; j < lookup.Length; j++)
            {
                byte palIndex = lookup[j];

                // 255th index is used for transparency
                if (palIndex == byte.MaxValue)
                {
                    palette[j] = BGRA.Transparent;
                }
                else
                {
                    palette[j] = pal[palIndex];
                }
            }

            assets.Palettes.AddPalette(0, i, palette);
        }

        // Lookup Palettes
        for (int s = 0; s < lookupFile.PaletteSwapTables.Length; s++)
        {
            // full black
            if (s == 3)
            {
                ReadOnlySpan<byte> lookup = paletteFile.PalLookups[0];

                BGRA[] palette = new BGRA[lookup.Length];

                for (int j = 0; j < lookup.Length; j++)
                {
                    byte palIndex = lookup[j];

                    // 255th index is used for transparency
                    if (palIndex == byte.MaxValue)
                    {
                        palette[j] = BGRA.Transparent;
                    }
                    else
                    {
                        palette[j] = BGRA.Black;
                    }
                }

                for (int i = 0; i < paletteFile.PalLookups.Length; i++)
                {
                    assets.Palettes.AddPalette(s + 1, i, palette);
                }

                continue;
            }

            // Shades
            for (int i = 0; i < paletteFile.PalLookups.Length; i++)
            {
                ReadOnlySpan<byte> swapTable = lookupFile.PaletteSwapTables[s];
                ReadOnlySpan<byte> lookup0 = paletteFile.PalLookups[i];

                Span<byte> lookup = new byte[swapTable.Length];

                for (int x = 0; x < lookup.Length; x++)
                {
                    lookup[x] = swapTable[lookup0[x]];
                }

                BGRA[] palette = new BGRA[lookup.Length];

                for (int j = 0; j < lookup.Length; j++)
                {
                    byte palIndex = lookup[j];

                    // 255th index is used for transparency
                    if (palIndex == byte.MaxValue)
                    {
                        palette[j] = BGRA.Transparent;
                    }
                    else
                    {
                        palette[j] = pal[palIndex];
                    }
                }

                assets.Palettes.AddPalette(s + 1, i, palette);
            }
        }

        foreach ((string name, var info) in textures)
        {
            assets.Add(name, new BuildTexture(name, info.Width, info.Height, info.Data, assets.Palettes)
            {
                LeftOffset = info.LeftOffset,
                TopOffset = info.TopOffset
            });
        }
    }

}
