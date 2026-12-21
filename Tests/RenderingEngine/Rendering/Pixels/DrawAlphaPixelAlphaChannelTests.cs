using System.Numerics;
using System.Runtime.Intrinsics;
using RenderingEngine.Rendering.Pixels;

namespace Tests.RenderingEngine.Rendering.Pixels;

// AI Assisted
/// <summary>
/// The scalar blend forces opaque alpha. Vector blends must agree for any source/destination alpha.
/// </summary>
public unsafe class DrawAlphaPixelAlphaChannelTests
{
    private const uint Source = 0x80112233u;
    private const uint Destination = 0xFF445566u;

    private static uint ScalarResult()
    {
        uint surface = Destination;
        DrawAlphaPixel.Draw(&surface, Source);
        return surface;
    }

    [Fact]
    public void Draw_SemiTransparentSource_ProducesOpaqueResult()
    {
        Assert.Equal(0xFFu, ScalarResult() >> 24);
    }

    [Fact]
    public void DrawLine_Vector256_SemiTransparentSource_MatchesScalar()
    {
        if (!Vector256.IsHardwareAccelerated) return;

        uint[] surface = new uint[Vector256<uint>.Count];
        Array.Fill(surface, Destination);
        fixed (uint* ptr = surface)
            DrawAlphaPixel.DrawLine(ptr, Vector256.Create(Source));

        Assert.All(surface, p => Assert.Equal(ScalarResult(), p));
    }

    [Fact]
    public void DrawLine_Vector128_SemiTransparentSource_MatchesScalar()
    {
        if (!Vector128.IsHardwareAccelerated) return;

        uint[] surface = new uint[Vector128<uint>.Count];
        Array.Fill(surface, Destination);
        fixed (uint* ptr = surface)
            DrawAlphaPixel.DrawLine(ptr, Vector128.Create(Source));

        Assert.All(surface, p => Assert.Equal(ScalarResult(), p));
    }

    [Fact]
    public void DrawLine_Vector_SemiTransparentSource_MatchesScalar()
    {
        uint[] surface = new uint[Vector<uint>.Count];
        Array.Fill(surface, Destination);
        fixed (uint* ptr = surface)
            DrawAlphaPixel.DrawLine(ptr, new Vector<uint>(Source));

        Assert.All(surface, p => Assert.Equal(ScalarResult(), p));
    }

    [Fact]
    public void DrawLine_Vector256_Masked_SemiTransparentSource_MatchesScalar()
    {
        if (!Vector256.IsHardwareAccelerated) return;

        uint[] surface = new uint[Vector256<uint>.Count];
        Array.Fill(surface, Destination);
        fixed (uint* ptr = surface)
            DrawAlphaPixel.DrawLine(ptr, Vector256.Create(Source), Vector256<uint>.AllBitsSet);

        Assert.All(surface, p => Assert.Equal(ScalarResult(), p));
    }
}
