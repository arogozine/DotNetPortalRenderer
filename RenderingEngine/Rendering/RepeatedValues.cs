using System.Numerics;

namespace RenderingEngine.Rendering;

internal static class RepeatedValues
{
    internal static bool RefineRepeatedValues<T>(
        scoped Span<T> repeatedValues,
        scoped Span<T> repeatedValues2)
        where T : unmanaged, IBinaryInteger<T>
    {
        bool repeated = false;

        for (int i = 0; i < repeatedValues.Length; i++)
        {
            T repeat_a = repeatedValues[i];
            T repeat_b = repeatedValues2[i];
            T repeat_min = T.Min(repeat_b, repeat_a);

            repeatedValues[i] = repeat_min;

            repeated = repeated || repeat_min > T.One;
        }

        // true if there are still repeated values after filtering
        return repeated;
    }

    internal static unsafe bool PopulateRepeatedValuesInPlace<T>(
        T* values, int length)
        where T : unmanaged, IBinaryInteger<T>
    {
        bool repeated = false;

        for (int i = 0; i < length;)
        {
            T count = T.One;
            T l = values[i];

            if (l == T.Zero)
            {
                i++;
                continue;
            }

            for (int j = i + 1; j < length && values[j] == l; j++)
            {
                count++;
            }

            repeated = repeated || count > T.One;

            for (; count > T.Zero; count--, i++)
            {
                values[i] = count;
            }
        }

        return repeated;
    }

    internal static bool PopulateRepeatedValuesInPlace<T>(
        scoped Span<T> values)
        where T : unmanaged, IBinaryInteger<T>
    {
        bool repeated = false;

        for (int i = 0; i < values.Length;)
        {
            T count = T.One;
            T l = values[i];

            if (l == T.Zero)
            {
                i++;
                continue;
            }

            for (int j = i + 1; j < values.Length && values[j] == l; j++)
            {
                count++;
            }

            repeated = repeated || count > T.One;

            for (; count > T.Zero; count--, i++)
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
