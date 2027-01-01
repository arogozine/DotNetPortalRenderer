using Tooling;

namespace RenderingEngine.Rendering.Memory;

/// <summary>
/// the buffers with an entry per screen column. Both render threads share them, each writing its own columns.
/// AI Assisted
/// </summary>
internal sealed unsafe class ColumnBuffers : IDisposable
{
    private const int BufferCount = 14;

    private readonly AlignedMemoryPool _pool;

    public ColumnBuffers(int width)
    {
        _pool = AlignedMemoryPool.GeneratePool(width, BufferCount);

        int next = 0;

        Window = new ColumnWindow(Take<RenderColumnStatus>(), Take<int>(), Take<int>(), width);
        Rows = new WallRows(Take<int>(), Take<int>(), Take<int>(), Take<int>(), Take<int>(), width);
        Texels = new TexelColumns(Take<int>(), Take<int>(), Take<int>(), Take<int>(), Take<int>());
        DistancePtr = Take<float>();

        Debug.Assert(next == BufferCount);

        // every buffer has four bytes per column
        T* Take<T>() where T : unmanaged => _pool.GetBucketPtr<T>(next++);
    }

    public ColumnWindow Window { get; }
    public WallRows Rows { get; }
    public TexelColumns Texels { get; }

    /// <summary>the depth of the wall in each column, for its second texture</summary>
    public float* DistancePtr { get; }

    /// <summary>
    /// opens the columns of <paramref name="strip"/>, all of them by default, of a screen <paramref name="height"/> rows high.
    /// The others are finished, with an empty window.
    /// </summary>
    public void Reset(int height, ColumnRange? strip = null)
    {
        int width = Window.Status.Length;
        (int from, int to) = strip ?? new ColumnRange(0, width);

        Window.Status.Fill(RenderColumnStatus.FinishedRendering);
        Window.Status[from..to].Fill(RenderColumnStatus.NewRender);
        Window.CeilingStart.Clear();
        Window.FloorEnd.Clear();
        Window.FloorEnd[from..to].Fill(height);

        Rows.Bottom.Fill(height);
        Rows.PortalTop.Clear();
        Rows.PortalBottom.Clear();
        Rows.OpeningBottom.Clear();

        new Span<int>(Texels.TexelYPtr, width).Clear();
        new Span<int>(Texels.TexelYStepPtr, width).Clear();
    }

    public void Dispose() => _pool.Dispose();
}
