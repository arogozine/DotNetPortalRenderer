using System.Numerics;

namespace Tooling;

// AI Assisted
public static class ArrayExtensions
{
    extension (Array)
    {
        /// <summary>
        /// the first <paramref name="size"/> elements of <paramref name="array"/>, which is grown to a power of two
        /// if it is too short. Growing keeps the contents, and nothing is cleared.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Span<T> EnsureCapacityUnclearedSpan<T>(ref T[] array, int size)
        {
            if (array.Length < size)
            {
                Array.Resize(ref array, (int)BitOperations.RoundUpToPowerOf2((uint)size));
            }

            return array.AsSpan(0, size);
        }
    }
}
