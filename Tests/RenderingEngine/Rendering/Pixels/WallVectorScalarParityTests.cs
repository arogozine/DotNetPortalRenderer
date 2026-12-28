using System.Runtime.Intrinsics;
using Tooling;
using RenderingEngine.Rendering.Pixels;

namespace Tests.RenderingEngine.Rendering.Pixels;

// AI Assisted
/// <summary>
/// The V256/V128 wall paths must match the scalar RenderMultipleWallLines for the same lane data,
/// including lanes with staggered top/bottom bounds (shared window) and fully disjoint bounds.
/// </summary>
public unsafe class WallVectorScalarParityTests
{
    public enum Kind { Pow, Odd, Untiled }

    private const int Width = 480;
    private const int Height = 200;
    private const uint X = 16;
    private const uint Incr = 1u << 16;

    private static uint[] CreateTexture(int lanes, int textureHeight)
    {
        uint[] texture = new uint[lanes * textureHeight];
        for (int i = 0; i < texture.Length; i++)
            texture[i] = (uint)(i + 1);
        return texture;
    }

    private static int TextureHeightFor(Kind kind) => kind == Kind.Odd ? 48 : 64;

    private static uint[] Render(Kind kind, int lanes, bool scalar, uint[] start, uint[] end)
    {
        int textureHeight = TextureHeightFor(kind);
        uint[] screen = new uint[Width * Height];
        uint[] texture = CreateTexture(lanes, textureHeight);
        uint[] yPos = new uint[lanes];
        uint[] yIncr = new uint[lanes];
        uint[] texPos = new uint[lanes];
        uint[] startCopy = (uint[])start.Clone();
        uint[] endCopy = (uint[])end.Clone();

        for (int i = 0; i < lanes; i++)
        {
            yIncr[i] = Incr + (uint)i * 2048u;
            texPos[i] = (uint)(i * textureHeight);
        }

        fixed (uint* screenPtr = screen)
        fixed (uint* texturePtr = texture)
        fixed (uint* startPtr = startCopy)
        fixed (uint* endPtr = endCopy)
        fixed (uint* yPosPtr = yPos)
        fixed (uint* yIncrPtr = yIncr)
        fixed (uint* texPosPtr = texPos)
        {
            if (scalar)
            {
                switch (kind)
                {
                    case Kind.Pow:
                        ColumnRasterizer<DrawSimplePixel, PowerOfTwoWrap>.RenderMultipleWallLines((uint)lanes, Width, X,
                            textureHeight, startPtr, endPtr, yPosPtr, yIncrPtr, screenPtr, texPosPtr, texturePtr);
                        break;
                    case Kind.Odd:
                        ColumnRasterizer<DrawSimplePixel, ModuloWrap>.RenderMultipleWallLines((uint)lanes, Width, X,
                            textureHeight, startPtr, endPtr, yPosPtr, yIncrPtr, screenPtr, texPosPtr, texturePtr);
                        break;
                    default:
                        ColumnRasterizer<DrawSimplePixel, SingleWrap>.RenderMultipleWallLines((uint)lanes, Width, X,
                            textureHeight, startPtr, endPtr, yPosPtr, yIncrPtr, screenPtr, texPosPtr, texturePtr);
                        break;
                }
            }
            else if (lanes == Vector256<uint>.Count)
            {
                switch (kind)
                {
                    case Kind.Pow:
                        ColumnRasterizer<DrawSimplePixel, PowerOfTwoWrap>.RenderMultipleWallLinesV256<UnalignedMemory>(Width, X,
                            textureHeight, startPtr, endPtr, yPosPtr, yIncrPtr, screenPtr, texPosPtr, texturePtr);
                        break;
                    case Kind.Odd:
                        ColumnRasterizer<DrawSimplePixel, ModuloWrap>.RenderMultipleWallLinesV256<UnalignedMemory>(Width, X,
                            textureHeight, startPtr, endPtr, yPosPtr, yIncrPtr, screenPtr, texPosPtr, texturePtr);
                        break;
                    default:
                        ColumnRasterizer<DrawSimplePixel, SingleWrap>.RenderMultipleWallLinesV256<UnalignedMemory>(Width, X,
                            textureHeight, startPtr, endPtr, yPosPtr, yIncrPtr, screenPtr, texPosPtr, texturePtr);
                        break;
                }
            }
            else
            {
                switch (kind)
                {
                    case Kind.Pow:
                        ColumnRasterizer<DrawSimplePixel, PowerOfTwoWrap>.RenderMultipleWallLinesV128<UnalignedMemory>(Width, X,
                            textureHeight, startPtr, endPtr, yPosPtr, yIncrPtr, screenPtr, texPosPtr, texturePtr);
                        break;
                    case Kind.Odd:
                        ColumnRasterizer<DrawSimplePixel, ModuloWrap>.RenderMultipleWallLinesV128<UnalignedMemory>(Width, X,
                            textureHeight, startPtr, endPtr, yPosPtr, yIncrPtr, screenPtr, texPosPtr, texturePtr);
                        break;
                    default:
                        ColumnRasterizer<DrawSimplePixel, SingleWrap>.RenderMultipleWallLinesV128<UnalignedMemory>(Width, X,
                            textureHeight, startPtr, endPtr, yPosPtr, yIncrPtr, screenPtr, texPosPtr, texturePtr);
                        break;
                }
            }
        }

        return screen;
    }

    private static (uint[] start, uint[] end) SharedWindowBounds(int lanes)
    {
        uint[] start = new uint[lanes];
        uint[] end = new uint[lanes];
        for (int i = 0; i < lanes; i++)
        {
            start[i] = (uint)(20 + 5 * i);
            end[i] = (uint)(120 - 5 * i);
        }

        return (start, end);
    }

    private static (uint[] start, uint[] end) DisjointBounds(int lanes)
    {
        uint[] start = new uint[lanes];
        uint[] end = new uint[lanes];
        for (int i = 0; i < lanes; i++)
        {
            start[i] = (uint)(10 + 12 * i);
            end[i] = start[i] + 20;
        }

        return (start, end);
    }

    private static void AssertEqual(uint[] scalar, uint[] vector, int lanes)
    {
        for (int y = 0; y < Height; y++)
        for (int i = 0; i < lanes; i++)
        {
            int idx = y * Width + (int)X + i;
            Assert.True(scalar[idx] == vector[idx],
                $"Mismatch at lane={i}, y={y}: scalar 0x{scalar[idx]:X}, vector 0x{vector[idx]:X}");
        }
    }

    private static void RunParity(Kind kind, int lanes, Func<int, (uint[] start, uint[] end)> bounds)
    {
        (uint[] start, uint[] end) = bounds(lanes);
        AssertEqual(Render(kind, lanes, scalar: true, start, end),
            Render(kind, lanes, scalar: false, start, end), lanes);
    }

    [Theory]
    [InlineData(Kind.Pow)]
    [InlineData(Kind.Odd)]
    [InlineData(Kind.Untiled)]
    public void V256_SharedWindow_MatchesScalar(Kind kind)
    {
        if (!Vector256.IsHardwareAccelerated) return;
        RunParity(kind, Vector256<uint>.Count, SharedWindowBounds);
    }

    [Theory]
    [InlineData(Kind.Pow)]
    [InlineData(Kind.Odd)]
    [InlineData(Kind.Untiled)]
    public void V128_SharedWindow_MatchesScalar(Kind kind)
    {
        if (!Vector128.IsHardwareAccelerated) return;
        RunParity(kind, Vector128<uint>.Count, SharedWindowBounds);
    }

    [Theory]
    [InlineData(Kind.Pow)]
    [InlineData(Kind.Odd)]
    [InlineData(Kind.Untiled)]
    public void V256_DisjointBounds_MatchesScalar(Kind kind)
    {
        if (!Vector256.IsHardwareAccelerated) return;
        RunParity(kind, Vector256<uint>.Count, DisjointBounds);
    }

    [Theory]
    [InlineData(Kind.Pow)]
    [InlineData(Kind.Odd)]
    [InlineData(Kind.Untiled)]
    public void V128_DisjointBounds_MatchesScalar(Kind kind)
    {
        if (!Vector128.IsHardwareAccelerated) return;
        RunParity(kind, Vector128<uint>.Count, DisjointBounds);
    }

    [Theory]
    [InlineData(Kind.Pow)]
    [InlineData(Kind.Odd)]
    [InlineData(Kind.Untiled)]
    public void V256_UniformBounds_MatchesScalar(Kind kind)
    {
        if (!Vector256.IsHardwareAccelerated) return;
        RunParity(kind, Vector256<uint>.Count, static lanes =>
        {
            uint[] start = new uint[lanes];
            uint[] end = new uint[lanes];
            Array.Fill(start, 30u);
            Array.Fill(end, 90u);
            return (start, end);
        });
    }

    [Theory]
    [InlineData(Kind.Pow)]
    [InlineData(Kind.Odd)]
    [InlineData(Kind.Untiled)]
    public void V256_SharedWindow_LastLaneCoverage_MatchesSingleLaneScalar(Kind kind)
    {
        // The lane with the largest start must cover the same rows as when rendered alone.
        if (!Vector256.IsHardwareAccelerated) return;
        int lanes = Vector256<uint>.Count;
        (uint[] start, uint[] end) = SharedWindowBounds(lanes);
        uint[] vector = Render(kind, lanes, scalar: false, start, end);

        int last = lanes - 1;
        uint[] single = Render(kind, 1, scalar: true, [start[last]], [end[last]]);

        // single-lane render writes at column X; the vector render's last lane is at X + last
        for (int y = 0; y < Height; y++)
            Assert.True((single[y * Width + (int)X] != 0u) == (vector[y * Width + (int)X + last] != 0u),
                $"row {y}: coverage differs between single-lane scalar and lane {last} of the vector group");
    }

    [Theory]
    [InlineData(Kind.Pow)]
    [InlineData(Kind.Odd)]
    [InlineData(Kind.Untiled)]
    public void V256_UniformBounds_FirstRowMatchesStaggeredGroupConvention(Kind kind)
    {
        // A lane's first row must not depend on what its neighbours' bounds are.
        if (!Vector256.IsHardwareAccelerated) return;
        int lanes = Vector256<uint>.Count;

        uint[] uniformStart = new uint[lanes];
        uint[] uniformEnd = new uint[lanes];
        Array.Fill(uniformStart, 20u);
        Array.Fill(uniformEnd, 100u);
        uint[] staggeredStart = (uint[])uniformStart.Clone();
        staggeredStart[lanes - 1] = 30u;

        uint[] uniform = Render(kind, lanes, scalar: false, uniformStart, uniformEnd);
        uint[] staggered = Render(kind, lanes, scalar: false, staggeredStart, uniformEnd);

        Assert.Equal(uniform[20 * Width + (int)X] != 0u, staggered[20 * Width + (int)X] != 0u);
    }
}
