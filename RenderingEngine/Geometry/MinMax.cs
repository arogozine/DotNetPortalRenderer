using System.Numerics;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using Tooling;

namespace RenderingEngine.Geometry;

internal static class MinMax
{
    public static unsafe (uint min, uint max) GetMinMaxValue<I>(uint* ptr, int count)
        where I : IMemoryAlignment
    {
        uint max_agg = uint.MinValue;
        uint min_agg = uint.MaxValue;

        if (Vector256.IsHardwareAccelerated && count > Vector256<int>.Count)
        {
            while (count > Vector256<uint>.Count)
            {
                (uint min, uint max) = GetMinMaxValue(I.Load256(ptr));

                max_agg = Max(max_agg, max);
                min_agg = Min(min_agg, min);

                ptr += Vector256<uint>.Count;
                count -= Vector256<uint>.Count;
            }
        }

        while (count > 0)
        {
            max_agg = Max(max_agg, *ptr);
            min_agg = Min(min_agg, *ptr);

            ptr++;
            count--;
        }

        return (min_agg, max_agg);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static (uint min, uint max) GetMinMaxValue(Vector128<uint> value)
    {
        if (Sse41.IsSupported)
        {
            Vector128<uint> sMin = Sse2.Shuffle(value, 0b01_00_11_10);
            Vector128<uint> sMax = Sse2.Shuffle(value, 0b01_00_11_10);
            Vector128<uint> vMin = Sse41.Min(value, sMin);
            Vector128<uint> vMax = Sse41.Max(value, sMax);

            sMin = Sse2.Shuffle(vMin, 0b10_11_00_01);
            sMax = Sse2.Shuffle(vMax, 0b10_11_00_01);
            vMin = Sse41.Min(vMin, sMin);
            vMax = Sse41.Max(vMax, sMax);

            return (vMin.ToScalar(), vMax.ToScalar());
        }
        else
        {
            Vector128<uint> vMin = Vector128.MinNative(value, Vector128.ShuffleNative(value, Vector128.Create(2u, 3u, 0u, 1u)));
            Vector128<uint> vMax = Vector128.MaxNative(value, Vector128.ShuffleNative(value, Vector128.Create(2u, 3u, 0u, 1u)));
            vMin = Vector128.MinNative(vMin, Vector128.ShuffleNative(vMin, Vector128.Create(1u, 0u, 3u, 2u)));
            vMax = Vector128.MaxNative(vMax, Vector128.ShuffleNative(vMax, Vector128.Create(1u, 0u, 3u, 2u)));
            return (vMin.ToScalar(), vMax.ToScalar());
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static (int min, int max) GetMinMaxValue(Vector128<int> value)
    {
        if (Sse41.IsSupported)
        {
            Vector128<int> sMin = Sse2.Shuffle(value, 0b01_00_11_10);
            Vector128<int> sMax = Sse2.Shuffle(value, 0b01_00_11_10);
            Vector128<int> vMin = Sse41.Min(value, sMin);
            Vector128<int> vMax = Sse41.Max(value, sMax);

            sMin = Sse2.Shuffle(vMin, 0b10_11_00_01);
            sMax = Sse2.Shuffle(vMax, 0b10_11_00_01);
            vMin = Sse41.Min(vMin, sMin);
            vMax = Sse41.Max(vMax, sMax);

            return (vMin.ToScalar(), vMax.ToScalar());
        }
        else
        {
            Vector128<int> vMin = Vector128.MinNative(value, Vector128.ShuffleNative(value, Vector128.Create(2, 3, 0, 1)));
            Vector128<int> vMax = Vector128.MaxNative(value, Vector128.ShuffleNative(value, Vector128.Create(2, 3, 0, 1)));
            vMin = Vector128.MinNative(vMin, Vector128.ShuffleNative(vMin, Vector128.Create(1, 0, 3, 2)));
            vMax = Vector128.MaxNative(vMax, Vector128.ShuffleNative(vMax, Vector128.Create(1, 0, 3, 2)));

            return (vMin.ToScalar(), vMax.ToScalar());
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static (int min, int max) GetMinMaxValue(Vector256<int> v)
    {
        Vector128<int> lo = v.GetLower();
        Vector128<int> hi = v.GetUpper();

        Vector128<int> vMin = Sse41.IsSupported ? Sse41.Min(lo, hi) : Vector128.Min(lo, hi);
        Vector128<int> vMax = Sse41.IsSupported ? Sse41.Max(lo, hi) : Vector128.Max(lo, hi);

        if (Sse41.IsSupported)
        {
            Vector128<int> sMin = Sse2.Shuffle(vMin.AsInt32(), 0b01_00_11_10).AsInt32();
            Vector128<int> sMax = Sse2.Shuffle(vMax.AsInt32(), 0b01_00_11_10).AsInt32();
            vMin = Sse41.Min(vMin, sMin);
            vMax = Sse41.Max(vMax, sMax);

            sMin = Sse2.Shuffle(vMin.AsInt32(), 0b10_11_00_01).AsInt32();
            sMax = Sse2.Shuffle(vMax.AsInt32(), 0b10_11_00_01).AsInt32();
            vMin = Sse41.Min(vMin, sMin);
            vMax = Sse41.Max(vMax, sMax);
        }
        else
        {
            // fallback
            vMin = Vector128.MinNative(vMin, Vector128.ShuffleNative(vMin, Vector128.Create(2, 3, 0, 1)));
            vMax = Vector128.MinNative(vMax, Vector128.ShuffleNative(vMax, Vector128.Create(2, 3, 0, 1)));
            vMin = Vector128.MinNative(vMin, Vector128.ShuffleNative(vMin, Vector128.Create(1, 0, 3, 2)));
            vMax = Vector128.MinNative(vMax, Vector128.ShuffleNative(vMax, Vector128.Create(1, 0, 3, 2)));
        }

        return (vMin.ToScalar(), vMax.ToScalar());
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static (uint Min, uint Max) GetMinMaxValue(Vector256<uint> v)
    {
        Vector128<uint> lo = v.GetLower();
        Vector128<uint> hi = v.GetUpper();

        Vector128<uint> vMin = Sse41.IsSupported ? Sse41.Min(lo, hi) : Vector128.Min(lo, hi);
        Vector128<uint> vMax = Sse41.IsSupported ? Sse41.Max(lo, hi) : Vector128.Max(lo, hi);

        if (Sse41.IsSupported)
        {
            Vector128<uint> sMin = Sse2.Shuffle(vMin, 0b01_00_11_10);
            Vector128<uint> sMax = Sse2.Shuffle(vMax, 0b01_00_11_10);
            vMin = Sse41.Min(vMin, sMin);
            vMax = Sse41.Max(vMax, sMax);

            sMin = Sse2.Shuffle(vMin, 0b10_11_00_01);
            sMax = Sse2.Shuffle(vMax, 0b10_11_00_01);
            vMin = Sse41.Min(vMin, sMin);
            vMax = Sse41.Max(vMax, sMax);
        }
        else
        {
            // fallback
            vMin = Vector128.MinNative(vMin, Vector128.ShuffleNative(vMin, Vector128.Create(2u, 3u, 0u, 1u)));
            vMax = Vector128.MinNative(vMax, Vector128.ShuffleNative(vMax, Vector128.Create(2u, 3u, 0u, 1u)));
            vMin = Vector128.MinNative(vMin, Vector128.ShuffleNative(vMin, Vector128.Create(1u, 0u, 3u, 2u)));
            vMax = Vector128.MinNative(vMax, Vector128.ShuffleNative(vMax, Vector128.Create(1u, 0u, 3u, 2u)));
        }

        return (vMin.ToScalar(), vMax.ToScalar());
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int Max(int a, int b) => a > b ? a : b;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int Min(int a, int b) => a < b ? a : b;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static uint Max(uint a, uint b) => a > b ? a : b;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static uint Min(uint a, uint b) => a < b ? a : b;
}
