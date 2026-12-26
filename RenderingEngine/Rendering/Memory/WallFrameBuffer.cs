using SoftwareRendererModels.RenderState;
using RenderingEngine.Rendering.Walls;

namespace RenderingEngine.Rendering.Memory;

// AI Assisted
/// <summary>
/// the per-view state of the walls of one renderer. Map walls are stored at their index (&gt;= 0).
/// Walls of mirrored copies take negative indices from an arena that is reset with the mirror table.
/// Chunks never move, so references stay valid when a copy is added.
/// </summary>
internal sealed class WallFrameBuffer
{
    private const int ChunkShift = 8;
    private const int ChunkSize = 1 << ChunkShift;
    private const int ChunkMask = ChunkSize - 1;

    private WallFrame[][] _mapChunks = [];
    private WallFrame[][] _copyChunks = [];
    private int _copyCount;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ref WallFrame For(RenderableWall wall)
    {
        ref WallFrame frame = ref wall.Index >= 0
            ? ref MapSlot(wall.Index)
            : ref CopySlot(-wall.Index - 1);

        if (!frame.Initialized)
        {
            frame = WallFrame.Fresh;
        }

        return ref frame;
    }

    /// <summary>
    /// allocates and clears the frames of every map wall. Both render threads read the frames, and the first read of
    /// a missing chunk grows the chunk array, so this has to run before the first frame.
    /// </summary>
    public void PrepareMapWalls(RenderableSector[] sectors)
    {
        for (int s = 0; s < sectors.Length; s++)
        {
            RenderableWall[] walls = sectors[s].Walls;

            for (int w = 0; w < walls.Length; w++)
            {
                ref WallFrame frame = ref MapSlot(walls[w].Index);
                frame = WallFrame.Fresh;
            }
        }
    }

    /// <summary>
    /// a fresh frame for a wall of a mirrored copy. Returns its index, which is negative.
    /// </summary>
    public int AcquireCopy()
    {
        ref WallFrame frame = ref CopySlot(_copyCount);
        frame = WallFrame.Fresh;
        _copyCount++;

        return -_copyCount;
    }

    public void ResetCopies()
    {
        _copyCount = 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ref WallFrame MapSlot(int index)
    {
        int chunk = index >> ChunkShift;

        if (chunk >= _mapChunks.Length)
        {
            GrowTo(ref _mapChunks, chunk);
        }

        return ref _mapChunks[chunk][index & ChunkMask];
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ref WallFrame CopySlot(int index)
    {
        int chunk = index >> ChunkShift;

        if (chunk >= _copyChunks.Length)
        {
            GrowTo(ref _copyChunks, chunk);
        }

        return ref _copyChunks[chunk][index & ChunkMask];
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void GrowTo(ref WallFrame[][] chunks, int chunk)
    {
        int oldLength = chunks.Length;
        Array.Resize(ref chunks, chunk + 1);

        for (int i = oldLength; i < chunks.Length; i++)
        {
            chunks[i] = new WallFrame[ChunkSize];
        }
    }
}
