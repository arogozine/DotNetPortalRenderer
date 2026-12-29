using BuildAssetLoader.Map;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using System.Runtime.InteropServices;
using Loading.Build;

namespace Tests.Loading.Build;

// AI Assisted
public class BuildSpriteConverterTests
{
    private const int CStatOffset = 12;
    private const int YRepeatOffset = 21;

    [Theory]
    [InlineData((SpriteCStat)0, 1f)]
    [InlineData(SpriteCStat.Translucent, 0.5f)]
    [InlineData(SpriteCStat.Wall, 1f)]
    [InlineData(SpriteCStat.Wall | SpriteCStat.Translucent, 0.5f)]
    [InlineData(SpriteCStat.Floor, 1f)]
    [InlineData(SpriteCStat.Floor | SpriteCStat.Translucent, 0.5f)]
    public void ExtractSprites_TranslucentFlag_HalvesAlpha(SpriteCStat stat, float alpha)
    {
        byte[] bytes = new byte[Marshal.SizeOf<SpriteType>()];
        BitConverter.TryWriteBytes(bytes.AsSpan(CStatOffset), (ushort)stat);

        SpriteState sprite = BuildSpriteConverter
            .ExtractSprites(MemoryMarshal.Cast<byte, SpriteType>(bytes.AsSpan()), new SectorType[1], [], new AssetStore())[0]
            .Build();

        Assert.Equal(alpha, sprite.Sprite.Texture.Alpha);
    }

    [Theory]
    [InlineData(SpriteCStat.Floor, 64, 0f)]
    [InlineData((SpriteCStat)0, 64, 64f)]
    [InlineData(SpriteCStat.Wall, 64, 64f)]
    [InlineData((SpriteCStat)0, 63, 64f)]  // Build rounds the middle of an odd height up
    [InlineData(SpriteCStat.Wall, 63, 64f)]
    public void ExtractSprites_RealCentered_LowersTheBottomByHalfTheHeight(SpriteCStat stat, int tileHeight, float lowered)
    {
        SpriteState sprite = Extract(stat, tileHeight);
        SpriteState centered = Extract(stat | SpriteCStat.RealCentered, tileHeight);

        Assert.Equal(2f, sprite.Sprite.Texture.YScale);
        Assert.Equal(2f, centered.Sprite.Texture.YScale);
        Assert.Equal(sprite.Height - lowered, centered.Height);

        static SpriteState Extract(SpriteCStat stat, int tileHeight)
        {
            byte[] bytes = new byte[Marshal.SizeOf<SpriteType>()];
            BitConverter.TryWriteBytes(bytes.AsSpan(CStatOffset), (ushort)stat);
            bytes[YRepeatOffset] = 64;

            var assets = new AssetStore();
            assets.Add("TILE_0", new DoomTexture("TILE_0", 64, tileHeight, new BGRA[64 * tileHeight]));

            return BuildSpriteConverter
                .ExtractSprites(MemoryMarshal.Cast<byte, SpriteType>(bytes.AsSpan()), new SectorType[1], [], assets)[0]
                .Build();
        }
    }
}
