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
    }
}
