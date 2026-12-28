using System.Numerics;
using Tooling;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Pixels;
using RenderingEngine.Rendering.Sprites;
using RenderingEngine.Snapshot;

namespace Tests.RenderingEngine.Rendering.Pixels;

// AI Assisted
/// <summary>
/// RenderSpriteHorizontally and the plane rasteriser process groups of columns together.
/// Rendering the same columns one at a time is the reference.
/// </summary>
public unsafe class SpriteHorizontalAndFlatParityTests
{
    private const int Width = 480;
    private const int Height = 200;

    // ---- RenderSpriteHorizontally ----

    private static uint[] RenderSprite(bool grouped, int lanes, uint[] start, uint[] end)
    {
        uint[] screen = new uint[Width * Height];
        uint[] texture = new uint[lanes * 64];
        for (int i = 0; i < texture.Length; i++)
            texture[i] = (uint)(i + 1);

        using AlignedMemoryPool buffers = AlignedMemoryPool.GeneratePool(lanes + 16, 6);
        Span<ushort> repeated = buffers.GetBucket<ushort>(0)[..lanes];
        Span<uint> from = buffers.GetBucket<uint>(1)[..lanes];
        Span<uint> to = buffers.GetBucket<uint>(2)[..lanes];
        Span<uint> texX = buffers.GetBucket<uint>(3)[..lanes];
        Span<uint> texY = buffers.GetBucket<uint>(4)[..lanes];
        Span<uint> texIncr = buffers.GetBucket<uint>(5)[..lanes];

        for (int i = 0; i < lanes; i++)
        {
            repeated[i] = grouped ? (ushort)(i == 0 ? lanes : 0) : (ushort)1;
            from[i] = start[i];
            to[i] = end[i];
            texX[i] = (uint)(i * 64);
            texY[i] = 0;
            texIncr[i] = 1u << 16;
        }

        fixed (uint* screenPtr = screen)
        fixed (uint* texturePtr = texture)
        fixed (ushort* repeatedPtr = repeated)
        fixed (uint* fromPtr = from)
        fixed (uint* toPtr = to)
        fixed (uint* texXPtr = texX)
        fixed (uint* texYPtr = texY)
        fixed (uint* texIncrPtr = texIncr)
        {
            RowSpriteRasterizer<DrawSimplePixel>.RenderSpriteHorizontally(0, lanes - 1, Width, repeatedPtr,
                texturePtr, screenPtr, fromPtr, toPtr, texXPtr, texYPtr, texIncrPtr);
        }

        return screen;
    }

    [Fact]
    public void RenderSpriteHorizontally_StaggeredLanes_MatchesPerColumnRender()
    {
        int lanes = Vector<uint>.Count;
        uint[] start = new uint[lanes];
        uint[] end = new uint[lanes];
        for (int i = 0; i < lanes; i++)
        {
            start[i] = (uint)(20 + 4 * i);
            end[i] = (uint)(80 - 4 * i);
        }

        uint[] single = RenderSprite(false, lanes, start, end);
        uint[] group = RenderSprite(true, lanes, start, end);

        for (int y = 0; y < Height; y++)
        for (int x = 0; x < lanes; x++)
            Assert.True(single[y * Width + x] == group[y * Width + x],
                $"Mismatch at x={x}, y={y}: single 0x{single[y * Width + x]:X}, group 0x{group[y * Width + x]:X}");
    }

    [Fact]
    public void RenderSpriteHorizontally_ColumnsWithNoSharedRow_MatchesPerColumnRender()
    {
        int lanes = Vector<uint>.Count;
        uint[] start = new uint[lanes];
        uint[] end = new uint[lanes];
        for (int i = 0; i < lanes; i++)
        {
            start[i] = i < lanes / 2 ? 10u : 60u;
            end[i] = i < lanes / 2 ? 30u : 90u;
        }

        uint[] single = RenderSprite(false, lanes, start, end);
        uint[] group = RenderSprite(true, lanes, start, end);

        for (int y = 0; y < Height; y++)
        for (int x = 0; x < lanes; x++)
            Assert.True(single[y * Width + x] == group[y * Width + x],
                $"Mismatch at x={x}, y={y}: single 0x{single[y * Width + x]:X}, group 0x{group[y * Width + x]:X}");
    }

    [Fact]
    public void RenderSpriteHorizontally_FourLaneAlignedStartWithWideGroup_MatchesPerColumnRender()
    {
        // x=4 is 16-byte aligned but not 32-byte aligned, so an aligned load of a wider vector would fault.
        const int firstX = 4;
        const int lanes = 24;
        uint[] start = new uint[firstX + lanes];
        uint[] end = new uint[firstX + lanes];
        for (int i = 0; i < lanes; i++)
        {
            start[firstX + i] = (uint)(20 + i);
            end[firstX + i] = (uint)(90 - i);
        }

        uint[] single = RenderSpriteFrom(firstX, lanes, grouped: false, start, end);
        uint[] group = RenderSpriteFrom(firstX, lanes, grouped: true, start, end);

        for (int y = 0; y < Height; y++)
        for (int x = firstX; x < firstX + lanes; x++)
            Assert.True(single[y * Width + x] == group[y * Width + x], $"Mismatch at x={x}, y={y}");
    }

    private static uint[] RenderSpriteFrom(int firstX, int lanes, bool grouped, uint[] start, uint[] end)
    {
        int size = firstX + lanes;
        uint[] screen = new uint[Width * Height];
        uint[] texture = new uint[size * 64];
        for (int i = 0; i < texture.Length; i++)
            texture[i] = (uint)(i + 1);

        using AlignedMemoryPool buffers = AlignedMemoryPool.GeneratePool(size + 16, 6);
        Span<ushort> repeated = buffers.GetBucket<ushort>(0)[..lanes];
        Span<uint> from = buffers.GetBucket<uint>(1)[..size];
        Span<uint> to = buffers.GetBucket<uint>(2)[..size];
        Span<uint> texX = buffers.GetBucket<uint>(3)[..size];
        Span<uint> texY = buffers.GetBucket<uint>(4)[..size];
        Span<uint> texIncr = buffers.GetBucket<uint>(5)[..size];

        for (int i = 0; i < lanes; i++)
            repeated[i] = grouped ? (ushort)(i == 0 ? lanes : 0) : (ushort)1;

        for (int x = 0; x < size; x++)
        {
            from[x] = start[x];
            to[x] = end[x];
            texX[x] = (uint)(x * 64);
            texY[x] = 0;
            texIncr[x] = 1u << 16;
        }

        fixed (uint* screenPtr = screen)
        fixed (uint* texturePtr = texture)
        fixed (ushort* repeatedPtr = repeated)
        fixed (uint* fromPtr = from)
        fixed (uint* toPtr = to)
        fixed (uint* texXPtr = texX)
        fixed (uint* texYPtr = texY)
        fixed (uint* texIncrPtr = texIncr)
        {
            RowSpriteRasterizer<DrawSimplePixel>.RenderSpriteHorizontally(firstX, firstX + lanes - 1, Width, repeatedPtr,
                texturePtr, screenPtr, fromPtr, toPtr, texXPtr, texYPtr, texIncrPtr);
        }

        return screen;
    }

    [Fact]
    public void RenderSpriteHorizontally_UniformLanes_DrawsHalfOpenRange()
    {
        int lanes = Vector<uint>.Count;
        uint[] start = new uint[lanes];
        uint[] end = new uint[lanes];
        Array.Fill(start, 30u);
        Array.Fill(end, 70u);

        uint[] group = RenderSprite(true, lanes, start, end);

        for (int y = 0; y < Height; y++)
        for (int x = 0; x < lanes; x++)
            Assert.Equal(y >= 30 && y < 70, group[y * Width + x] != 0u);
    }

    // ---- PlaneRasterizer ----

    private const int FlatLanes = 8;
    private const int TextureSize = 64;

    private static uint[] RenderFlat(bool grouped, int[] from, int[] to)
    {
        uint[] screen = new uint[Width * Height];
        uint[] texture = new uint[TextureSize * TextureSize];
        for (int i = 0; i < texture.Length; i++)
            texture[i] = (uint)(i + 1);

        // padded: the renderer loads whole vectors past the last row it draws
        float[] incrCache = new float[Height + 64];
        for (int y = 0; y < incrCache.Length; y++)
            incrCache[y] = 0.5f + y * 0.0137f;

        int columns = from.Length;
        ushort[] repeated = new ushort[columns];
        for (int i = 0; i < columns; i++)
            repeated[i] = grouped ? (ushort)(columns - i) : (ushort)1;

        int[] fromPadded = new int[columns + 16];
        int[] toPadded = new int[columns + 16];
        from.CopyTo(fromPadded, 0);
        to.CopyTo(toPadded, 0);

        fixed (uint* screenPtr = screen)
        fixed (uint* texturePtr = texture)
        fixed (float* incrPtr = incrCache)
        fixed (ushort* repeatedPtr = repeated)
        fixed (int* fromPtr = fromPadded)
        fixed (int* toPtr = toPadded)
        {
            var eye = new EyeVectors(new Eye { Sin = 0.3f, Cos = 0.95f, X = 3f, Y = 5f });
            var mapping = new FloorSpriteMapping(in eye, 40f, TextureSize, TextureSize, spriteAngle: 0f, Vector2.Zero, xScale: 2f, yScale: 2f);
            var spans = new PlaneSpans(repeatedPtr, fromPtr, toPtr, 0, columns - 1);

            mapping.Draw<DrawSimplePixel>(in spans, incrPtr, texturePtr, screenPtr, Width);
        }

        return screen;
    }

    private static (int[] from, int[] to) StaggeredFlatBounds()
    {
        int[] from = new int[FlatLanes];
        int[] to = new int[FlatLanes];
        for (int i = 0; i < FlatLanes; i++)
        {
            from[i] = 40 + 6 * i;
            to[i] = 150 - 6 * i;
        }

        return (from, to);
    }

    [Fact]
    public void DrawPlane_StaggeredLanes_MatchesPerColumnRender()
    {
        if (Vector<int>.Count != FlatLanes) return;
        (int[] from, int[] to) = StaggeredFlatBounds();

        uint[] single = RenderFlat(false, from, to);
        uint[] group = RenderFlat(true, from, to);

        for (int y = 0; y < Height; y++)
        for (int x = 0; x < FlatLanes; x++)
            Assert.True(single[y * Width + x] == group[y * Width + x],
                $"Mismatch at x={x}, y={y}: single 0x{single[y * Width + x]:X}, group 0x{group[y * Width + x]:X}");
    }

    [Fact]
    public void DrawPlane_StaggeredLanes_TopRowsLandOnTheirOwnRows()
    {
        // Top rows of a lane group must advance down the screen, not pile onto one row.
        if (Vector<int>.Count != FlatLanes) return;
        (int[] from, int[] to) = StaggeredFlatBounds();
        uint[] group = RenderFlat(true, from, to);

        int minTop = from[0];
        int maxTop = from[FlatLanes - 1];

        // lane 0 starts first: every row from its start up to the shared window must be filled
        for (int y = from[0]; y < maxTop; y++)
            Assert.True(group[y * Width] != 0u, $"lane 0 missing row {y} in the top region");

        // lanes that start at maxTop or later own nothing above it
        for (int y = minTop; y < maxTop; y++)
            Assert.Equal(0u, group[y * Width + FlatLanes - 1]);
    }

    [Fact]
    public void DrawPlane_UniformLanes_MatchesPerColumnRender()
    {
        if (Vector<int>.Count != FlatLanes) return;
        int[] from = new int[FlatLanes];
        int[] to = new int[FlatLanes];
        Array.Fill(from, 50);
        Array.Fill(to, 140);

        uint[] single = RenderFlat(false, from, to);
        uint[] group = RenderFlat(true, from, to);

        for (int y = 0; y < Height; y++)
        for (int x = 0; x < FlatLanes; x++)
            Assert.True(single[y * Width + x] == group[y * Width + x], $"Mismatch at x={x}, y={y}");
    }

    [Fact]
    public void Draw_GroupWithoutSharedRowsBeforeSharingColumns_MatchesPerColumnRender()
    {
        // the first group is drawn column by column, the columns after it in groups and a remainder
        int columns = 3 * Vector<int>.Count + 3;
        int[] from = new int[columns];
        int[] to = new int[columns];

        for (int x = 0; x < columns; x++)
        {
            bool split = x < Vector<int>.Count;
            from[x] = split ? (x & 1) == 0 ? 20 : 100 : 40 + x % 5;
            to[x] = split ? (x & 1) == 0 ? 80 : 160 : 150 - x % 7;
        }

        uint[] single = RenderFlat(false, from, to);
        uint[] group = RenderFlat(true, from, to);

        Assert.Equal(single, group);
    }
}
