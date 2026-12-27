using System.Numerics;

namespace RenderingEngine.Rendering;

internal static class RepeatedValues
{
    internal static unsafe bool PopulateRepeatedValuesInPlace<T>(
        T* values, int length)
        where T : unmanaged, IBinaryInteger<T>
    {
        return PopulateRepeatedValuesInPlace(new Span<T>(values, length));
    }

    internal static bool PopulateRepeatedValuesInPlace<T>(
        scoped Span<T> values)
        where T : unmanaged, IBinaryInteger<T>
    {
        bool repeated = false;

        for (int i = 0; i < values.Length;)
        {
            T l = values[i];

            int end = values[(i + 1)..].IndexOfAnyExcept(l);
            end = end < 0 ? values.Length : i + 1 + end;

            if (l == T.Zero)
            {
                i = end;
                continue;
            }

            T count = T.CreateTruncating(end - i);
            repeated = repeated || count > T.One;

            for (; i < end; count--, i++)
            {
                values[i] = count;
            }
        }

        return repeated;
    }

    internal static bool PopulateRepeatedValues<T>(
        scoped Span<ushort> repeatedCount,
        scoped ReadOnlySpan<T> values)
        where T : unmanaged, IBinaryInteger<T>
    {
        bool repeated = false;

        for (int i = 0; i < values.Length;)
        {
            T l = values[i];

            int j = i + 1;

            while (j < values.Length && values[j] == l)
                j++;

            ushort count = (ushort)(j - i);
            repeated = repeated || count > 1;

            for (; count > 0; count--, i++)
            {
                repeatedCount[i] = count;
            }
        }

        return repeated;
    }
}
