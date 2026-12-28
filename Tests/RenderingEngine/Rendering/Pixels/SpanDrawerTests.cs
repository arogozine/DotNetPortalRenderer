using Tooling;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Pixels;

namespace Tests.RenderingEngine.Rendering.Pixels;

/// <summary>
/// Stored output of the column kernels, for each wrap and pixel operation. Runs of 1 to 17 columns reach the
/// V256, V128, scalar group and single column paths, on every hardware setting.
/// AI Assisted
/// </summary>
public unsafe class SpanDrawerTests
{
    public enum Wrap { PowerOfTwo, Tiled, Untiled }

    public enum PixelOp { Simple, Transparent, Alpha }

    public enum Rows { Level, Uneven, Disjoint, Touching }

    private const int Width = 32;
    private const int Height = 128;
    private const int MaxRun = 17;
    private static readonly int[] Starts = [0, 1, 4, 5];

    public static TheoryData<Wrap, PixelOp> Cases()
    {
        var cases = new TheoryData<Wrap, PixelOp>();

        foreach (Wrap wrap in Enum.GetValues<Wrap>())
        {
            foreach (PixelOp op in Enum.GetValues<PixelOp>())
            {
                cases.Add(wrap, op);
            }
        }

        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void DrawColumns_MatchesStoredOutput(Wrap wrap, PixelOp op)
    {
        var lines = new List<string>();

        foreach (Rows rows in Enum.GetValues<Rows>())
        {
            for (int run = 1; run <= MaxRun; run++)
            {
                foreach (int start in Starts)
                {
                    lines.Add($"{rows} run={run} start={start} {GoldenFile.Hash(Render(wrap, op, rows, start, run))}");
                }
            }
        }

        GoldenFile.Verify($"columns_{wrap}_{op}", lines);
    }

    private static (int Top, int Bottom) RowsOf(Rows rows, int column) => rows switch
    {
        Rows.Level => (8, 96),
        Rows.Uneven => (4 + (column * 7 % 13), 100 - (column * 5 % 11)),
        Rows.Disjoint => (column & 1) == 0 ? (4 + (column % 3), 34 + (column % 3)) : (70 + (column % 3), 100 + (column % 3)),
        _ => (column & 1) == 0 ? (10, 40) : (40, 70)
    };

    private static uint[] Render(Wrap wrap, PixelOp op, Rows rows, int start, int run)
    {
        int textureHeight = wrap == Wrap.PowerOfTwo ? 64 : 48;
        var random = new Random(7);

        // a fifth of the texels are see-through, and some of the rest are half transparent
        uint[] texture = new uint[Width * textureHeight];
        for (int i = 0; i < texture.Length; i++)
        {
            uint colour = (uint)random.Next(1 << 24);
            uint alpha = random.Next(3) == 0 ? 0x80U : 0xFFU;
            texture[i] = random.Next(5) == 0 ? 0U : (alpha << 24) | colour;
        }

        uint[] screen = new uint[Width * Height];
        for (int i = 0; i < screen.Length; i++)
        {
            screen[i] = 0xFF000000U | (uint)random.Next(1 << 24);
        }

        using AlignedMemoryPool buffers = AlignedMemoryPool.GeneratePool(Width, 6);
        uint* topPtr = (uint*)buffers.GetBucketPtr(0);
        uint* bottomPtr = (uint*)buffers.GetBucketPtr(1);
        uint* texelXPtr = (uint*)buffers.GetBucketPtr(2);
        uint* texelYPtr = (uint*)buffers.GetBucketPtr(3);
        uint* texelYStepPtr = (uint*)buffers.GetBucketPtr(4);
        ushort* runsPtr = (ushort*)buffers.GetBucketPtr(5);

        for (int i = 0; i < run; i++)
        {
            int x = start + i;
            (int top, int bottom) = RowsOf(rows, i);

            topPtr[x] = (uint)top;
            bottomPtr[x] = (uint)bottom;
            texelXPtr[x] = (uint)(x * textureHeight);
            texelYPtr[x] = (uint)(((x * 3 % 20) << 16) + (x * 0x1357));
            // without tiling a column stays below two texture heights
            texelYStepPtr[x] = wrap == Wrap.Untiled ? (uint)(0x8000 + (x * 0x123)) : (uint)(0x1_8000 + (x * 0x2345));
            runsPtr[i] = (ushort)(run - i);
        }

        var spans = new TexturedSpans(topPtr, bottomPtr, texelXPtr, texelYPtr, texelYStepPtr, runsPtr, start, start + run - 1);
        bool tiled = wrap != Wrap.Untiled;

        fixed (uint* texturePtr = texture)
        fixed (uint* screenPtr = screen)
        {
            switch (op)
            {
                case PixelOp.Simple:
                    SpanDrawer.DrawColumns<DrawSimplePixel>(in spans, texturePtr, screenPtr, Width, textureHeight, tiled);
                    break;
                case PixelOp.Transparent:
                    SpanDrawer.DrawColumns<DrawTransparentPixel>(in spans, texturePtr, screenPtr, Width, textureHeight, tiled);
                    break;
                default:
                    SpanDrawer.DrawColumns<DrawAlphaPixel>(in spans, texturePtr, screenPtr, Width, textureHeight, tiled);
                    break;
            }
        }

        return screen;
    }
}
