using BuildAssetLoader.Map;
using SoftwareRendererModels.FixedState;
using System.Runtime.InteropServices;
using RenderingEngine.Loading.Build;

namespace Tests.RenderingEngine.Loading.Build;

// AI Assisted
public class BuildSpriteConverterTests
{
    private const int CStatOffset = 12;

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

        SpriteDefinition sprite = BuildSpriteConverter
            .ExtractSprites(MemoryMarshal.Cast<byte, SpriteType>(bytes.AsSpan()), new SectorType[1], [], new AssetStore())[0]
            .Build();

        Assert.Equal(alpha, sprite.Texture.Alpha);
    }
}
