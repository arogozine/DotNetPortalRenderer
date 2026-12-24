// AI Assisted
using BenchmarkDotNet.Attributes;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Benchmark;

public class PointDistance
{
    private const int Count = 1024;

    private float[] _x = [];
    private float[] _y = [];
    private Vector2[] _r = [];

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(42);
        _x = new float[Count];
        _y = new float[Count];
        _r = new Vector2[Count];

        for (int i = 0; i < Count; i++)
        {
            _x[i] = random.NextSingle() * 600f - 300f;
            _y[i] = random.NextSingle() * 600f - 300f;
            _r[i] = new Vector2(random.NextSingle() * 600f - 300f, random.NextSingle() * 600f - 300f);
        }
    }

    [Benchmark(Baseline = true)]
    public float Scalar()
    {
        float sum = 0f;
        for (int i = 0; i < Count; i++)
        {
            sum += DistanceScalar(_x[i], _y[i], _r[i]);
        }

        return sum;
    }

    [Benchmark]
    public float Vectorized()
    {
        float sum = 0f;
        for (int i = 0; i < Count; i++)
        {
            sum += DistanceVectorized(_x[i], _y[i], _r[i]);
        }

        return sum;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float DistanceScalar(float x, float y, Vector2 r)
    {
        float distX = x - r.X;
        float distY = y - r.Y;

        return MathF.Sqrt(distX * distX + distY * distY);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float DistanceVectorized(float x, float y, Vector2 r)
    {
        return Vector2.Distance(new Vector2(x, y), r);
    }
}
