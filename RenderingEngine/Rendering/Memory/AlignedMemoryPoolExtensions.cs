using Tooling;

namespace RenderingEngine.Rendering.Memory;

internal static unsafe class AlignedMemoryPoolExtensions
{
    extension (DynamicAlignedMemoryPool pool)
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Span<T> GetBucket<T>(SpriteCachePoolBucket bucket)
            where T : unmanaged
        {
            return pool.GetBucket<T>((int)bucket);
        }

        /// <summary>slot 0 is the open screen, slot n + 1 what is open behind the portals of depth n</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public LayerWindow LayerWindow(int slot, int width)
        {
            int offset = slot * width;

            return new LayerWindow(
                pool.GetBucket<int>(SpriteCachePoolBucket.WindowTop).Slice(offset, width),
                pool.GetBucket<int>(SpriteCachePoolBucket.WindowBottom).Slice(offset, width));
        }
    }
}
