namespace RenderingEngine.Rendering.Memory;

// AI Assisted
/// <summary>
/// working buffers of one render thread, with an entry per screen column. What is in them is only valid
/// within the draw call that filled them.
/// </summary>
internal readonly unsafe struct ColumnScratch
{
    public readonly int* RowsPtr;
    public readonly int* OtherRowsPtr;  // for work that needs a top and a bottom row per column
    public readonly ushort* RunsPtr;  // repeat counts for the core renderers

    public ColumnScratch(int* rowsPtr, int* otherRowsPtr, ushort* runsPtr)
    {
        RowsPtr = rowsPtr;
        OtherRowsPtr = otherRowsPtr;
        RunsPtr = runsPtr;
    }
}
