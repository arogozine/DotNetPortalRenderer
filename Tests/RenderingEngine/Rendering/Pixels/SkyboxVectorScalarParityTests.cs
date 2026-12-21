using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Rendering.Pixels;

namespace Tests.RenderingEngine.Rendering.Pixels;

// AI Assisted
/// <summary>
/// RenderSkybox has a vector path (a full group of lanes) and a scalar path (fewer lanes than a vector).
/// Both must produce the same pixels for the same per-column bounds. Single-lane calls are the reference.
/// </summary>
public unsafe class SkyboxVectorScalarParityTests
{
    public enum Kind { Pow, Odd }

    private const int Width = 480;
    private const int Height = 320;
    private const int TextureRows = 300;
    private const int MinTop = 50;
    private const int MaxBottom = 250;
    private const int Step = 10;

    private static readonly int LaneCount = Vector<int>.Count;

    private static uint[] CreateTexture(int textureWidth)
    {
        uint[] texture = new uint[textureWidth * TextureRows];
        for (int i = 0; i < texture.Length; i++)
            texture[i] = (uint)(i + 1);
        return texture;
    }

    private static uint[] Render(Kind kind, int textureWidth, bool grouped, int[] fromY, int[] toY)
    {
        int laneCount = fromY.Length;
        uint[] screen = new uint[Width * Height];
        uint[] texture = CreateTexture(textureWidth);
        int[] ceilingStart = new int[laneCount];
        int[] floorEnd = new int[laneCount];
        float[] angleCache = new float[laneCount];
        ushort[] repeatedCount = new ushort[laneCount];

        for (int i = 0; i < laneCount; i++)
        {
            floorEnd[i] = Height;
            angleCache[i] = 0.35f + i * 0.41f;
            repeatedCount[i] = grouped ? (ushort)(i == 0 ? laneCount : 0) : (ushort)1;
        }

        PlayerFrame player = new() { Angle = 0.2f };

        fixed (uint* screenPtr = screen)
        fixed (uint* texturePtr = texture)
        fixed (int* fromYPtr = fromY)
        fixed (int* toYPtr = toY)
        fixed (int* ceilingStartPtr = ceilingStart)
        fixed (int* floorEndPtr = floorEnd)
        fixed (float* angleCachePtr = angleCache)
        fixed (ushort* repeatedCountPtr = repeatedCount)
        {
            switch (kind)
            {
                case Kind.Pow:
                    CoreRendererForPowTextures<DrawSimplePixel>.RenderSkybox(player, 1, repeatedCountPtr, angleCachePtr,
                        screenPtr, texturePtr, 0, laneCount - 1, fromYPtr, toYPtr, ceilingStartPtr, floorEndPtr,
                        Width, textureWidth, 1f);
                    break;
                default:
                    CoreRendererForOddTextures<DrawSimplePixel>.RenderSkybox(player, 1, repeatedCountPtr, angleCachePtr,
                        screenPtr, texturePtr, 0, laneCount - 1, fromYPtr, toYPtr, ceilingStartPtr, floorEndPtr,
                        Width, textureWidth, 1f);
                    break;
            }
        }

        return screen;
    }

    private static void AssertScreensEqual(uint[] expected, uint[] actual, int laneCount)
    {
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < laneCount; x++)
        {
            uint e = expected[y * Width + x];
            uint a = actual[y * Width + x];
            Assert.True(e == a, $"Mismatch at x={x}, y={y}: scalar wrote 0x{e:X}, vector wrote 0x{a:X}");
        }
    }

    private static (int[] from, int[] to) StaggeredBounds()
    {
        int[] from = new int[LaneCount];
        int[] to = new int[LaneCount];
        for (int i = 0; i < LaneCount; i++)
        {
            from[i] = MinTop + i * Step;
            to[i] = MaxBottom - i * Step;
        }

        return (from, to);
    }

    [Theory]
    [InlineData(Kind.Pow, 64)]
    [InlineData(Kind.Odd, 64)]
    [InlineData(Kind.Odd, 48)]
    public void StaggeredLanes_VectorPathMatchesScalarPath(Kind kind, int textureWidth)
    {
        (int[] from, int[] to) = StaggeredBounds();

        uint[] scalar = Render(kind, textureWidth, grouped: false, from, to);
        uint[] vector = Render(kind, textureWidth, grouped: true, from, to);

        AssertScreensEqual(scalar, vector, LaneCount);
    }

    [Theory]
    [InlineData(Kind.Pow)]
    [InlineData(Kind.Odd)]
    public void StaggeredLanes_FirstRowOfEachLaneIsDrawn(Kind kind)
    {
        (int[] from, int[] to) = StaggeredBounds();
        uint[] vector = Render(kind, 64, grouped: true, from, to);

        for (int lane = 0; lane < LaneCount; lane++)
            Assert.True(vector[from[lane] * Width + lane] != 0u,
                $"lane {lane}: row {from[lane]} (the lane's first row) was not drawn");
    }

    [Theory]
    [InlineData(Kind.Pow)]
    [InlineData(Kind.Odd)]
    public void StaggeredLanes_NothingDrawnAtOrBelowLaneEnd(Kind kind)
    {
        (int[] from, int[] to) = StaggeredBounds();
        uint[] vector = Render(kind, 64, grouped: true, from, to);

        for (int lane = 0; lane < LaneCount; lane++)
            Assert.True(vector[to[lane] * Width + lane] == 0u,
                $"lane {lane}: row {to[lane]} (the lane's exclusive end) was overdrawn");
    }

    [Theory]
    [InlineData(Kind.Pow)]
    [InlineData(Kind.Odd)]
    public void IdenticalLanes_VectorPathMatchesScalarPath(Kind kind)
    {
        int[] from = new int[LaneCount];
        int[] to = new int[LaneCount];
        Array.Fill(from, 60);
        Array.Fill(to, 200);

        uint[] scalar = Render(kind, 64, grouped: false, from, to);
        uint[] vector = Render(kind, 64, grouped: true, from, to);

        AssertScreensEqual(scalar, vector, LaneCount);
    }

    [Theory]
    [InlineData(Kind.Pow)]
    [InlineData(Kind.Odd)]
    public void DisjointLanes_FallBackToPerColumnAndMatchScalar(Kind kind)
    {
        // lane windows that never share a row (min_b <= max_t) take the per-column fallback
        int[] from = new int[LaneCount];
        int[] to = new int[LaneCount];
        for (int i = 0; i < LaneCount; i++)
        {
            from[i] = 10 + i * 30;
            to[i] = from[i] + 20;
        }

        uint[] scalar = Render(kind, 64, grouped: false, from, to);
        uint[] vector = Render(kind, 64, grouped: true, from, to);

        AssertScreensEqual(scalar, vector, LaneCount);
    }

    [Theory]
    [InlineData(Kind.Pow)]
    [InlineData(Kind.Odd)]
    public void SingleLane_DrawsHalfOpenRange(Kind kind)
    {
        uint[] screen = Render(kind, 64, grouped: false, [80], [120]);

        for (int y = 0; y < Height; y++)
        {
            bool expected = y >= 80 && y < 120;
            Assert.Equal(expected, screen[y * Width] != 0u);
        }
    }
}
