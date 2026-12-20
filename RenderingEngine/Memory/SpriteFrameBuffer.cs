using SoftwareRendererModels.RenderState;
using System.Runtime.CompilerServices;

namespace RenderingEngine.Memory;

/// <summary>
/// AI Assisted: the per-view state of the sprites of one renderer. Map sprites are stored at their index (&gt;= 0).
/// Mirrored copies take negative indices from an arena that is reset every frame. Chunks never move, so references stay valid when a copy is added.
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
    public ref SpriteFrame For(RenderableSprite sprite)
    {
        ref SpriteFrame frame = ref sprite.Index >= 0
            ? ref MapSlot(sprite.Index)
            : ref CopySlot(-sprite.Index - 1);

        if (!frame.Initialized)
        {
            sprite.InitializeFrame(ref frame);
        }

        return ref frame;
    }

    /// <summary>AI Assisted: the floor outline of a sprite in this view. Only floor sprites use it.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ref FloorOutline Outline(RenderableSprite sprite)
    {
        if (sprite.Index >= 0)
        {
            return ref OutlineSlot(ref _mapOutlines, sprite.Index);
        }

        return ref OutlineSlot(ref _copyOutlines, -sprite.Index - 1);
    }

    /// <summary>
    /// AI Assisted: a fresh frame for a mirrored copy, which the caller fills with <see cref="SpriteFrame.CopyViewFrom"/>.
    /// Returns its index, which is negative.
    /// </summary>
    public int AcquireCopy()
    {
        ref SpriteFrame frame = ref CopySlot(_copyCount);
        frame = default;
        frame.Initialized = true;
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
