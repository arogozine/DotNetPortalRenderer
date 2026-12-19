using DoomAssetLoader;
using DoomAssetLoader.Texture;
using DoomAssetLoader.Wad;
using RenderingEngine.Engine;
using SkiaSharp;
using SoftwareRendererModels.FixedState;

namespace RenderingEngine.MapLoader;

[SkipLocalsInit]
internal static class DoomTextureImporter
{
    public static void ExtractAllPalettes(WadFile wad, AssetStore assets)
    {
        Dictionary<int, byte[]> colorMaps = WadLumpParser.ReadColorMap(wad[LumpType.ColorMap]);
        Dictionary<int, RGB[]> playPal = WadLumpParser.ReadPlaypal(wad[LumpType.PlayPal]);

        const int normalPalette = 0;
        ReadOnlySpan<BGRA> lookup = ToBGRA(playPal[normalPalette]);

        for (int i = 0; i < colorMaps.Count; i++)
        {
            ReadOnlySpan<byte> colorMap = colorMaps[i];
            BGRA[] palette = new BGRA[colorMap.Length];

            for (int j = 0; j < colorMap.Length; j++)
            {
                palette[j] = lookup[colorMap[j]];
            }

            assets.Palettes.AddPalette(i, palette);
        }

    }

    internal sealed class TextureInfo
    {
        public int Width { get; }
        public int Height { get; }
        public BGRA[] Data { get; }

        public short LeftOffset { get; init; }
        public short TopOffset { get; init; }

        public TextureInfo(int width, int height, BGRA[] data)
        {
            Width = width;
            Height = height;
            Data = data;
        }
    }

    private static bool TryDecodeImage(byte[] lumpBytes, [NotNullWhen(true)] out BGRA[]? bgra, out int width, out int height)
    {
        SKImage? image = SKImage.FromEncodedData(lumpBytes);

        if (image is null)
        {
            bgra = null;
            width = height = default;
            return false;
        }

        width = image.Width;
        height = image.Height;
        SKImageInfo info = new(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul);

        unsafe
        {
            bgra = new BGRA[info.BytesSize / sizeof(BGRA)];

            fixed (BGRA* ptr = bgra)
            {
                return image.ReadPixels(info, (IntPtr)ptr, info.RowBytes, 0, 0);
            }
        }
    }

    public static Dictionary<string, TextureInfo> ExtractSprites(WadFile wad)
    {
        Dictionary<int, RGB[]> playPal = WadLumpParser.ReadPlaypal(wad[LumpType.PlayPal]);

        Dictionary<string, TextureInfo> textures = [];

        const int normalPalette = 0;
        ReadOnlySpan<BGRA> palette = ToBGRA(playPal[normalPalette]);

        for (int l = 0; l < wad.Lumps.Count; l++)
        {
            WadLump wadLump = wad.Lumps[l];

            if (!wadLump.IsSprite || wadLump.Bytes.Length == 0)
            {
                continue;
            }

            // PNG
            if (WadLumpParser.IsPng(wadLump) && TryDecodeImage(wadLump.Bytes, out BGRA[]? png, out int width, out int height))
            {
                textures[wadLump.Name] = new TextureInfo(width, height, png)
                {
                    LeftOffset = 0,
                    TopOffset = 0
                };

                continue;
            }

            PatchHeader header = WadLumpParser.ReadPatchOrSprite(wadLump);

            BGRA[] texture = new BGRA[header.Width * header.Height];
            ref BGRA textureRef = ref MemoryMarshal.GetArrayDataReference(texture);

            for (int col = 0; col < header.Width; col++)
            {
                ReadOnlySpan<Post> column = CollectionsMarshal.AsSpan(header.Columns[col]);

                foreach (Post post in column)
                {
                    int y = post.TopDelta;

                    for (int i = 0; i < post.Length; i++)
                    {
                        byte paletteIndex = post.Data[i];
                        int destY = y + i;

                        BGRA color = palette[paletteIndex];

                        int index = col + (destY) * header.Width;

                        Unsafe.Add(ref textureRef, index) = color;
                    }
                }

            }

            textures[wadLump.Name] = new TextureInfo(header.Width, header.Height, texture)
            {
                LeftOffset = header.LeftOffset,
                TopOffset = header.TopOffset
            };
        }

        return textures;
    }

    public static Dictionary<string, TextureInfo> ExtractTextures(WadFile wad)
    {
        Dictionary<string, TextureInfo> textures = [];

        if (wad[LumpType.Texture1] is { } textureLump1)
        {
            ExtractTextures(wad, textureLump1, textures);
        }

        if (wad[LumpType.Texture2] is { } textureLump2)
        {
            ExtractTextures(wad, textureLump2, textures);
        }

        return textures;
    }

    private static void ExtractTextures(WadFile wad, WadLump textureLump, Dictionary<string, TextureInfo> textures)
    {
        Dictionary<int, RGB[]> playPal = WadLumpParser.ReadPlaypal(wad[LumpType.PlayPal]);
        Span<string> patchNames = WadLumpParser.ReadPNames(wad[LumpType.PNames]);
        Span<TextureDefinition> textureList = WadLumpParser.ReadTexture(textureLump);

        const int normalPalette = 0;
        ReadOnlySpan<BGRA> palette = ToBGRA(playPal[normalPalette]);

        for (int t = 0; t < textureList.Length; t++)
        {
            ref TextureDefinition textureDefinition = ref textureList[t];
            int height = textureDefinition.Height;
            int width = textureDefinition.Width;

            BGRA[] texture = new BGRA[textureDefinition.Width * textureDefinition.Height];
            ref BGRA textureRef = ref MemoryMarshal.GetArrayDataReference(texture);

            for (int patchIndex = 0; patchIndex < textureDefinition.Patches.Length; patchIndex++)
            {
                ref PatchDescriptor patch = ref textureDefinition.Patches[patchIndex];
                string patchName = patchNames[patch.Number];

                PatchHeader header = WadLumpParser.ReadPatchOrSprite(wad[patchName]);

                int originX = Math.Max((short)0, patch.XOffset);
                int originY = Math.Max((short)0, patch.YOffset);

                for (int col = 0; col < header.Width; col++)
                {
                    int x = originX + col;

                    // clip to texture bounds
                    if (x < 0 || x >= width)
                    {
                        continue;
                    }

                    ReadOnlySpan<Post> column = CollectionsMarshal.AsSpan(header.Columns[col]);

                    foreach (Post post in column)
                    {
                        int y = originY + post.TopDelta;

                        for (int i = 0; i < post.Length; i++)
                        {
                            if (y + i >= 0 && y + i < height)
                            {
                                byte paletteIndex = post.Data[i];

                                int destY = y + i;

                                BGRA color = palette[paletteIndex];

                                int index = x + (destY) * width;

                                Unsafe.Add(ref textureRef, index) = color;
                            }
                        }

                    }

                }
            }

            textures[textureDefinition.Name] = new TextureInfo(textureDefinition.Width, textureDefinition.Height, texture);
        }
    }

    public static Dictionary<string, TextureInfo> ExtractFloorTextures(WadFile wad)
    {
        Dictionary<int, byte[]> colorMaps = WadLumpParser.ReadColorMap(wad[LumpType.ColorMap]);
        Dictionary<int, RGB[]> playPal = WadLumpParser.ReadPlaypal(wad[LumpType.PlayPal]);

        const int brightestColormap = 0;
        const int normalPalette = 0;
        ReadOnlySpan<BGRA> palette = ToBGRA(playPal[normalPalette]);
        ReadOnlySpan<byte> colorMap = colorMaps[brightestColormap];

        Dictionary<string, TextureInfo> flats = [];

        // palette 0 is used in most situations
        // byte 0 will have the number of the palette color

        for (int i = 0; i < wad.Lumps.Count; i++)
        {
            WadLump wadLump = wad.Lumps[i];

            if (!wadLump.IsFlat || wadLump.Bytes.Length == 0)
            {
                continue;
            }

            // PNG
            if (WadLumpParser.IsPng(wadLump) && TryDecodeImage(wadLump.Bytes, out BGRA[]? png, out int width, out int height))
            {
                flats[wadLump.Name] = new TextureInfo(width, height, png);
                continue;
            }

            ReadOnlySpan<byte> bytes = wadLump.Bytes;
            BGRA[] texture = new BGRA[bytes.Length];
            ref BGRA textureRef = ref MemoryMarshal.GetArrayDataReference(texture);

            for (int c = 0; c < bytes.Length; c++)
            {
                int colorMapIndex = bytes[c];
                int paletteIndex = colorMap[colorMapIndex];
                BGRA color = palette[paletteIndex];
                Unsafe.Add(ref textureRef, c) = color;
            }

            flats[wadLump.Name] = new TextureInfo(64, 64, texture);
        }

        return flats;
    }

    [SkipLocalsInit]
    private static ReadOnlySpan<BGRA> ToBGRA(ReadOnlySpan<RGB> rgb)
    {
        ref RGB color = ref MemoryMarshal.GetReference(rgb);

        Span<BGRA> bgra = new BGRA[rgb.Length];

        for (int i = 0; i < rgb.Length; i++)
        {
            // Calling "new BGRA" is extremely slow
            const uint Alpha = (uint)byte.MaxValue << 24;
            uint b = color.B;
            uint g = (uint)color.G << 8;
            uint r = (uint)color.R << 16;

            bgra[i] = b | g | r | Alpha;

            color = ref Unsafe.Add(ref color, 1);
        }

        return bgra;
    }
}
