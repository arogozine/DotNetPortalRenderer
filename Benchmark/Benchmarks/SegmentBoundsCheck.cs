// AI Assisted
using BenchmarkDotNet.Attributes;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Benchmark;

public class SegmentBoundsCheck
{
    private const int Count = 1024;

    private Vector2[] _p = [];
    private Vector2[] _q = [];
    private Vector2[] _r = [];

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(42);
        _p = new Vector2[Count];
        _q = new Vector2[Count];
        _r = new Vector2[Count];

        for (int i = 0; i < Count; i++)
        {
            Vector2 p = new(random.NextSingle() * 600f - 300f, random.NextSingle() * 600f - 300f);
            Vector2 q = new(random.NextSingle() * 600f - 300f, random.NextSingle() * 600f - 300f);
            float t = random.NextSingle() * 1.4f - 0.2f;

            _p[i] = p;
            _q[i] = q;
            _r[i] = p + (q - p) * t;
        }
    }

    [Benchmark(Baseline = true)]
    public int Scalar()
    {
        int hits = 0;
        for (int i = 0; i < Count; i++)
        {
            hits += OnSegmentScalar(_p[i], _q[i], _r[i]) ? 1 : 0;
        }

        return hits;
    }

    [Benchmark]
    public int Vectorized()
    {
        int hits = 0;
        for (int i = 0; i < Count; i++)
        {
            hits += OnSegmentVectorized(_p[i], _q[i], _r[i]) ? 1 : 0;
        }

        return hits;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool OnSegmentScalar(Vector2 p, Vector2 q, Vector2 r)
    {
        return MathF.Min(p.X, q.X) <= r.X && r.X <= MathF.Max(p.X, q.X)
            && MathF.Min(p.Y, q.Y) <= r.Y && r.Y <= MathF.Max(p.Y, q.Y);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool OnSegmentVectorized(Vector2 p, Vector2 q, Vector2 r)
    {
        Vector2 low = Vector2.Min(p, q);
        Vector2 high = Vector2.Max(p, q);

        return Vector2.GreaterThanOrEqualAll(r, low) && Vector2.LessThanOrEqualAll(r, high);
    }
}
