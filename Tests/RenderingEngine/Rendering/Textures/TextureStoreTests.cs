using SoftwareRendererModels.FixedState;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RenderingEngine.Rendering.Textures;

namespace Tests.RenderingEngine.Rendering.Textures;

// AI Assisted
public class TextureStoreTests
{
    private const int Width = 4;
    private const int Height = 3;

    private static DoomTexture CreateTexture()
    {
        var data = new BGRA[Width * Height];

        for (int i = 0; i < data.Length; i++)
        {
            data[i] = new BGRA((byte)i, (byte)(i * 2), (byte)(i * 3), 255);
        }

        return new DoomTexture("TEST", Width, Height, data);
    }

    private static uint[] Read(ref uint first)
    {
        return MemoryMarshal.CreateSpan(ref first, Width * Height).ToArray();
    }

    [Fact]
    public void GetBinaryRef_SameKey_ReturnsTheSameMemory()
    {
        var store = new TextureStore();
        DoomTexture texture = CreateTexture();

        ref uint first = ref store.GetBinaryRef<uint>(texture, 0, 0, TextureTransform.Normal);
        ref uint second = ref store.GetBinaryRef<uint>(texture, 0, 0, TextureTransform.Normal);

        Assert.True(Unsafe.AreSame(ref first, ref second));
    }

    [Fact]
    public void GetBinaryRef_OtherShade_ReturnsADifferentImage()
    {
        var store = new TextureStore();
        DoomTexture texture = CreateTexture();

        ref uint bright = ref store.GetBinaryRef<uint>(texture, 0, 0, TextureTransform.Normal);
        ref uint dark = ref store.GetBinaryRef<uint>(texture, 0, 200, TextureTransform.Normal);

        Assert.False(Unsafe.AreSame(ref bright, ref dark));
        Assert.NotEqual(Read(ref bright), Read(ref dark));
    }

    [Fact]
    public void GetBinaryRef_FlippedX_IsTheFlipOfTheNormalImage()
    {
        var store = new TextureStore();
        DoomTexture texture = CreateTexture();

        ref uint normal = ref store.GetBinaryRef<uint>(texture, 0, 0, TextureTransform.Normal);
        ref uint flipped = ref store.GetBinaryRef<uint>(texture, 0, 0, TextureTransform.FlippedX);

        BGRA[] normalImage = MemoryMarshal.Cast<uint, BGRA>(Read(ref normal)).ToArray();
        BGRA[] expected = TextureTransformHelper.FlipTextureX(Height, Width, normalImage);

        Assert.Equal(MemoryMarshal.Cast<BGRA, uint>(expected).ToArray(), Read(ref flipped));
    }

    [Fact]
    public void GetBinaryRef_ConcurrentRequests_AllSeeTheSameImage()
    {
        var store = new TextureStore();
        DoomTexture texture = CreateTexture();
        uint[] expected = Read(ref store.GetBinaryRef<uint>(texture, 0, 0, TextureTransform.Normal));

        var results = new uint[64][];

        Parallel.For(0, results.Length, i =>
        {
            results[i] = Read(ref store.GetBinaryRef<uint>(texture, 0, 0, TextureTransform.Normal));
        });

        Assert.All(results, result => Assert.Equal(expected, result));
    }
}
