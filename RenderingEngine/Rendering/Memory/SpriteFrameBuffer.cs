using RenderingEngine.Rendering.Sprites;

namespace RenderingEngine.Rendering.Memory;

/// <summary>
/// The per-view state of the sprites of one renderer. The frame of a sprite is stored at the index of its state (&gt;= 0).
/// Mirrored copies take negative indices from an arena that is reset every frame. Chunks never move, so references stay valid when a copy is added.
/// AI Assisted.
/// </summary>
internal sealed class SpriteFrameBuffer
{
    private const int ChunkShift = 8;
    private const int ChunkSize = 1 << ChunkShift;
    private const int ChunkMask = ChunkSize - 1;

    private SpriteFrame[][] _mapChunks = [];
    private SpriteFrame[][] _copyChunks = [];
    private FloorOutline[][] _mapOutlines = [];
    private FloorOutline[][] _copyOutlines = [];
    private int _copyCount;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ref SpriteFrame For(SpriteInstance sprite)
    {
        if (sprite.FrameIndex >= 0)
        {
            return ref MapSlot(sprite.FrameIndex);
        }

        return ref CopySlot(-sprite.FrameIndex - 1);
    }

    /// <summary>the floor outline of a sprite in this view. Only floor sprites use it.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ref FloorOutline Outline(SpriteInstance sprite)
    {
        if (sprite.FrameIndex >= 0)
        {
            return ref OutlineSlot(ref _mapOutlines, sprite.FrameIndex);
        }

        return ref OutlineSlot(ref _copyOutlines, -sprite.FrameIndex - 1);
    }

    /// <summary>
    /// an empty frame for a mirrored copy.
    /// Returns its index, which is negative.
    /// </summary>
    public int AcquireCopy()
    {
        ref SpriteFrame frame = ref CopySlot(_copyCount);
        frame = default;
        _copyCount++;

        return -_copyCount;
    }

    public void ResetCopies()
    {
        _copyCount = 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ref SpriteFrame MapSlot(int index)
    {
        int chunk = index >> ChunkShift;

        if (chunk >= _mapChunks.Length)
        {
            GrowTo(ref _mapChunks, chunk);
        }

        return ref _mapChunks[chunk][index & ChunkMask];
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ref SpriteFrame CopySlot(int index)
    {
        int chunk = index >> ChunkShift;

        if (chunk >= _copyChunks.Length)
        {
            GrowTo(ref _copyChunks, chunk);
        }

        return ref _copyChunks[chunk][index & ChunkMask];
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ref FloorOutline OutlineSlot(ref FloorOutline[][] chunks, int index)
    {
        int chunk = index >> ChunkShift;

        if (chunk >= chunks.Length)
        {
            GrowOutlines(ref chunks, chunk);
        }

        return ref chunks[chunk][index & ChunkMask];
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void GrowOutlines(ref FloorOutline[][] chunks, int chunk)
    {
        int oldLength = chunks.Length;
        Array.Resize(ref chunks, chunk + 1);

        for (int i = oldLength; i < chunks.Length; i++)
        {
            chunks[i] = new FloorOutline[ChunkSize];
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void GrowTo(ref SpriteFrame[][] chunks, int chunk)
    {
        int oldLength = chunks.Length;
        Array.Resize(ref chunks, chunk + 1);

        for (int i = oldLength; i < chunks.Length; i++)
        {
            chunks[i] = new SpriteFrame[ChunkSize];
        }
    }
}
