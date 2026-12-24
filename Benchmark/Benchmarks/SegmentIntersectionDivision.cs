// AI Assisted
using BenchmarkDotNet.Attributes;
using RenderingEngine.Geometry;
using System.Runtime.CompilerServices;

namespace Benchmark;

public class SegmentIntersectionDivision
{
    private const int Count = 1024;

    private float[] _rayDirX = [];
    private float[] _rx1 = [];
    private float[] _ry1 = [];
    private float[] _d2x = [];
    private float[] _d2y = [];

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(42);
        _rayDirX = new float[Count];
        _rx1 = new float[Count];
        _ry1 = new float[Count];
        _d2x = new float[Count];
        _d2y = new float[Count];

        for (int i = 0; i < Count; i++)
        {
            _rayDirX[i] = random.NextSingle() * 2f - 1f;
            _rx1[i] = random.NextSingle() * 600f - 300f;
            _ry1[i] = random.NextSingle() * 600f - 300f;
            _d2x[i] = random.NextSingle() * 600f - 300f;
            _d2y[i] = random.NextSingle() * 600f - 300f;
        }
    }

    [Benchmark(Baseline = true)]
    public float TwoDivisions()
    {
        float sum = 0f;
        for (int i = 0; i < Count; i++)
        {
            if (SlopeMath.TryGetSegmentIntersectionZero2(_rayDirX[i], _rx1[i], _ry1[i], _d2x[i], _d2y[i], out float distanceX, out float distanceY))
            {
                sum += distanceX + distanceY;
            }
        }

        return sum;
    }

    [Benchmark]
    public float SingleDivision()
    {
        float sum = 0f;
        for (int i = 0; i < Count; i++)
        {
            if (TryGetSegmentIntersectionSingleDivision(_rayDirX[i], _rx1[i], _ry1[i], _d2x[i], _d2y[i], out float distanceX, out float distanceY))
            {
                sum += distanceX + distanceY;
            }
        }

        return sum;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool TryGetSegmentIntersectionSingleDivision(
        float rayDirX,
        float rx1, float ry1,
        float d2x, float d2y,
        out float distanceX,
        out float distanceY)
    {
        distanceX = 0f;
        distanceY = 0f;

        float denominator = MathF.FusedMultiplyAdd(rayDirX, d2y, -d2x);

        if (MathF.Abs(denominator) < float.Epsilon)
        {
            return false;
        }

        float inverseDenominator = 1f / denominator;
        float u = (rx1 - ry1 * rayDirX) * inverseDenominator;

        if (u < 0f || u > 1f)
        {
            return false;
        }

        float t = MathF.FusedMultiplyAdd(rx1, d2y, -ry1 * d2x) * inverseDenominator;

        if (t < 0f)
        {
            return false;
        }

        distanceY = t;
        distanceX = t * rayDirX;

        return true;
    }
}
