using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Sprites;

namespace Tests.RenderingEngine.Rendering.Sprites;

/// <summary>
/// AI Assisted
/// </summary>
public unsafe class SpanWriterTests
{
    private const int Width = 8;

    [Fact]
    public void Finish_DrawnAndSkippedColumns_CountsEachRun()
    {
        int* texels = stackalloc int[5 * Width];
        ushort* runs = stackalloc ushort[Width];
        var columns = Columns(texels);

        var writer = new SpanWriter(in columns, runs, 2, 6);
        writer.Set(2, 1, 9, 3, 4, 5);
        writer.Set(3, 1, 9, 3, 4, 5);
        writer.Skip(4);
        writer.Set(5, 1, 9, 3, 4, 5);
        writer.Set(6, 2, 8, 6, 7, 10);
        TexturedSpans spans = writer.Finish();

        Assert.Equal((2, 6), (spans.FromX, spans.ToX));
        Assert.Equal(new ushort[] { 2, 1, 0, 2, 1 }, new Span<ushort>(spans.RunsPtr, 5).ToArray());
        Assert.Equal((2u, 8u, 6u, 7u, 10u),
            (spans.TopPtr[6], spans.BottomPtr[6], spans.TexelXPtr[6], spans.TexelYPtr[6], spans.TexelYStepPtr[6]));
    }

    [Fact]
    public void FinishPlane_OneColumn_IsARunOfOne()
    {
        int* texels = stackalloc int[5 * Width];
        ushort* runs = stackalloc ushort[Width];
        var columns = Columns(texels);

        var writer = new SpanWriter(in columns, runs, 3, 3);
        writer.Set(3, 1, 9);
        var spans = writer.FinishPlane();

        Assert.Equal(1, spans.RunsPtr[0]);
        Assert.Equal((1, 9), (spans.TopPtr[0], spans.BottomPtr[0]));
    }

    private static TexelColumns Columns(int* texels) =>
        new(texels, texels + Width, texels + (2 * Width), texels + (3 * Width), texels + (4 * Width));
}
