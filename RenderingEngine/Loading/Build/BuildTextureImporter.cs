using BuildAssetLoader.Texture;
using SoftwareRendererModels.FixedState;

namespace RenderingEngine.Loading.Build;

internal static class BuildTextureImporter
{
    internal static Dictionary<string, TextureInfo> ExtractTextures(List<ArtFile> artFiles)
    {
        Dictionary<string, TextureInfo> textures = [];

        Span<ArtFile> artFileSpan = CollectionsMarshal.AsSpan(artFiles);

        // Art File can have many tiles (textures)
        // Each tile is simply an X by Y index into the palette
        // where 255 is transparent

        for (int s = 0; s < artFileSpan.Length; s++)
        {
            ArtFile artFile = artFileSpan[s];

            short localTileNum = (short)artFile.LocalTileStart;

            for (int j = 0; j < artFile.Tiles.Length; j++)
            {
                TileType tile = artFile.Tiles[j];

                ReadOnlySpan<byte> pixels = tile.Pixels;

                if (pixels.Length != 0)
                {
                    byte[] texture = new byte[pixels.Length];

                    int i = 0;

                    for (int y = 0; y < tile.YSize; y++)
                    {
                        int index = y;

                        for (int x = 0; x < tile.XSize; x++)
                        {
                            byte palIndex = pixels[index];
                            texture[i] = palIndex;
                            i++;
                            index += tile.YSize;
                        }
                    }

                    string name = ToTile(localTileNum);

                    textures.Add(name, new TextureInfo(tile.XSize, tile.YSize, texture)
                    {
                        // signed bytes in the ART file
                        LeftOffset = (sbyte)tile.Properties.OffsetX,
                        TopOffset = (sbyte)tile.Properties.OffsetY,
                    });
                }

                localTileNum++;

            }
        }

        return textures;
    }

    internal sealed class TextureInfo
    {
        public int Width { get; }
        public int Height { get; }
        public byte[] Data { get; }
        public short LeftOffset { get; init; }
        public short TopOffset { get; init; }

        public TextureInfo(int width, int height, byte[] data)
        {
            Width = width;
            Height = height;
            Data = data;
        }
    }

    [SkipLocalsInit]
    internal static ReadOnlySpan<BGRA> ToBGRA(ReadOnlySpan<RGB> rgb)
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

            // Only 6-bits are used for color information, so each byte will need to be
            // multiplied by 4

            b <<= 2;
            g <<= 2;
            r <<= 2;

            bgra[i] = b | g | r | Alpha;

            color = ref Unsafe.Add(ref color, 1);
        }

        return bgra;
    }

    internal static string ToTile(int tileNumber) => $"TILE_{tileNumber}";
}
