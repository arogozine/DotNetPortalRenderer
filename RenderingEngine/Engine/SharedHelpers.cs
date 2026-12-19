using System.Numerics;

namespace RenderingEngine.Engine;

internal static class SharedHelpers
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int EnsureOffsetIsPositive(int length, int offset)
    {
        offset %= length;

        if (offset < 0)
        {
            offset = length + offset;
        }

        return offset;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool IsPowerOfTwo(int n)
    {
        return n > 0 && (n & (n - 1)) == 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T Clamp<T>(T value, T min, T max)
        where T : INumber<T>
    {
        if (value < min)
        {
            return min;
        }
        else if (value > max)
        {
            return max;
        }

        return value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool Within<T>(T value, T from, T to)
        where T : IComparisonOperators<T, T, bool>
    {
        return value > from && value < to;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool WithinInclusive<T>(T value, T from, T to)
        where T : IComparisonOperators<T, T, bool>
    {
        return value >= from && value <= to;
    }
}
