// AI Assisted
using BenchmarkDotNet.Attributes;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Benchmark;

public class SlopeHeightReciprocal
{
    private const int Count = 1024;

    private Vector2[] _points = [];
    private Vector2 _pointA;
    private Vector2 _pointB;
    private float _ceilingSlope;
    private float _floorSlope;
    private float _inverseDistance;

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(42);
        _points = new Vector2[Count];

        for (int i = 0; i < Count; i++)
        {
            _points[i] = new Vector2(random.NextSingle() * 600f - 300f, random.NextSingle() * 600f - 300f);
        }

        _pointA = new Vector2(-120f, 45f);
        _pointB = new Vector2(210f, -80f);
        _ceilingSlope = 0.25f;
        _floorSlope = -0.5f;

        _inverseDistance = 1f / (_pointB - _pointA).Length();
    }

    [Benchmark(Baseline = true)]
    public float LengthAndDividePerCall()
    {
        float sum = 0f;
        for (int i = 0; i < Count; i++)
        {
            (float floorZ, float ceilZ) = HeightLengthAndDivide(_points[i]);
            sum += floorZ + ceilZ;
        }

        return sum;
    }

    [Benchmark]
    public float CachedReciprocal()
    {
        float sum = 0f;
        for (int i = 0; i < Count; i++)
        {
            (float floorZ, float ceilZ) = HeightCachedReciprocal(_points[i]);
            sum += floorZ + ceilZ;
        }

        return sum;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private (float FloorZ, float CeilZ) HeightLengthAndDivide(Vector2 point)
    {
        Vector2 dist = _pointB - _pointA;
        float distance = dist.Length();
        Vector2 offsetVec = point - _pointA;
        float offset = dist.X * offsetVec.Y - dist.Y * offsetVec.X;

        return (_floorSlope * offset / distance, _ceilingSlope * offset / distance);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private (float FloorZ, float CeilZ) HeightCachedReciprocal(Vector2 point)
    {
        Vector2 dist = _pointB - _pointA;
        Vector2 offsetVec = point - _pointA;
        float offset = dist.X * offsetVec.Y - dist.Y * offsetVec.X;
        float scaledOffset = offset * _inverseDistance;

        return (_floorSlope * scaledOffset, _ceilingSlope * scaledOffset);
    }
}
