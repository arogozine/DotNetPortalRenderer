using System.Runtime.InteropServices;
using BuildAssetLoader.Texture;
using RenderingEngine.Loading.Build;
using Xunit;

namespace Tests.RenderingEngine.Loading.Build;

// AI Assisted
public class BuildTextureImporterTests
{
    [Theory]
    [InlineData(0x03, 0xFE, 3, -2)]
    [InlineData(0x80, 0x7F, -128, 127)]
    public void ExtractTextures_TileOffsetsAreSigned(byte x, byte y, int left, int top)
    {
        PropType properties = MemoryMarshal.Read<PropType>([0, x, y, 0]);
        var art = new ArtFile
        {
            ArtNum = 0,
            ArtVersion = 1,
            LocalTileStart = 0,
            LocalTileEnd = 0,
            Tiles = [new TileType(new byte[4], (0, 4), 2, 2, properties)]
        };

        BuildTextureImporter.TextureInfo info = BuildTextureImporter.ExtractTextures([art])["TILE_0"];

        Assert.Equal(left, info.LeftOffset);
        Assert.Equal(top, info.TopOffset);
    }
}
