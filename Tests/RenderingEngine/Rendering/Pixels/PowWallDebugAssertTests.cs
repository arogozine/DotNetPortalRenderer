using System.Runtime.Intrinsics;
using Tooling;
using RenderingEngine.Rendering.Pixels;

namespace Tests.RenderingEngine.Rendering.Pixels;

// AI Assisted
public unsafe class PowWallDebugAssertTests
{
    [Fact]
    public void RenderMultipleWallLinesV256_TexturePositionPastTextureHeight_WrapsWithoutAssert()
    {
        // Pow textures wrap Y with a mask, so a start position beyond the texture height is legal input.
        if (!Vector256.IsHardwareAccelerated) return;

        const int lanes = 8, width = 480, textureHeight = 64;
        uint[] screen = new uint[width * 100];
        uint[] texture = new uint[lanes * textureHeight];
        for (int i = 0; i < texture.Length; i++) texture[i] = (uint)(i + 1);

        uint[] start = new uint[lanes]; Array.Fill(start, 10u);
        uint[] end = new uint[lanes]; Array.Fill(end, 20u);
        uint[] yPos = new uint[lanes]; Array.Fill(yPos, 70u << 16);
        uint[] incr = new uint[lanes]; Array.Fill(incr, 1u << 16);
        uint[] texPos = new uint[lanes];
        for (int i = 0; i < lanes; i++) texPos[i] = (uint)(i * textureHeight);

        fixed (uint* screenPtr = screen)
        fixed (uint* texturePtr = texture)
        fixed (uint* startPtr = start)
        fixed (uint* endPtr = end)
        fixed (uint* yPosPtr = yPos)
        fixed (uint* incrPtr = incr)
        fixed (uint* texPosPtr = texPos)
        {
            ColumnRasterizer<DrawSimplePixel, PowerOfTwoWrap>.RenderMultipleWallLinesV256<UnalignedMemory>(
                width, 0, textureHeight, startPtr, endPtr, yPosPtr, incrPtr, screenPtr, texPosPtr, texturePtr);
        }

        Assert.Equal(texture[70 & 63], screen[10 * width]);
    }
}
