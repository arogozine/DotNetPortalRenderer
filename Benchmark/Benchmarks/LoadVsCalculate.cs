using RenderingEngine.Memory;
using System.Numerics;
using System.Runtime.CompilerServices;
using BenchmarkDotNet.Attributes;
using RenderingEngine.Engine;
using Tooling;

namespace Benchmark.Benchmarks;

public unsafe class LoadVsCalculate
{
    private AlignedMemoryPool _memoryPool;
    private int _x = 7;
    private readonly int _pixelWidth = 1280;
    private readonly int _pixelHeight = 720;
    private float* _xMapPosMultiplierCache;
    private float* _cameraHeightToMapYPos;

    private Vector<int> _widthDiv2V;
    private Vector<float> _xPosIncrV;
    private Vector<int> _xIncrV;
    private Vector<int> _widthDiv2V2;
    
    [GlobalSetup]
    public void Setup()
    {
        _x = new Random().Next(0, _pixelHeight - 32);
        
        _widthDiv2V = Vector.Create(_pixelWidth >> 1);
        _xPosIncrV = Vector.Create(1f / (_pixelWidth * -EngineConstants.HeightToWidthRatio));
        _xIncrV = Vector.CreateSequence(0, 1);
        _widthDiv2V2 = _widthDiv2V - _xIncrV;
        
        _memoryPool = AlignedMemoryPool.GeneratePool(_pixelWidth, 2);

        _xMapPosMultiplierCache = (float*)_memoryPool.GetBucketPtr(0);
        _cameraHeightToMapYPos = (float*)_memoryPool.GetBucketPtr(1);

        int width = _pixelWidth;
        int height = _pixelHeight;
        int halfHeightInt = _pixelHeight / 2;

        for (int y = 0; y < height; y++)
        {
            int lower = halfHeightInt - y;
            if (lower == 0)
            {
                lower = 1;
            }

            _cameraHeightToMapYPos[y] = height / (float)lower;
        }

        float xPosIncr = 1f / (width * -EngineConstants.HeightToWidthRatio);
        int widthDiv2 = width / 2;

        for (int x = 0; x < width; x++)
        {
            _xMapPosMultiplierCache[x] = (widthDiv2 - x) * xPosIncr;
        }
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        
    }

    [Benchmark(Baseline = true)]
    public Vector<float> Load()
    {
        return Vector.Load(_cameraHeightToMapYPos + _x);
    }

    [Benchmark]
    public Vector<float> Calculate()
    {
        Vector<int> widthDiv2V = Vector.Create(_pixelWidth >> 1);
        Vector<float> xPosIncrV = Vector.Create(1f / (_pixelWidth * -EngineConstants.HeightToWidthRatio));
        Vector<int> xIncrV = Vector.CreateSequence(0, 1);
        
        Vector<float> diff = Vector.ConvertToSingle(widthDiv2V - Vector.Create(_x) - xIncrV);
        Vector<float> xMapPosMultiplierCacheV = diff * xPosIncrV;

        return xMapPosMultiplierCacheV;
    }
    
    [Benchmark]
    public Vector<float> Calculate2()
    {
        Vector<float> diff = Vector.ConvertToSingle(_widthDiv2V2 - Vector.Create(_x));
        Vector<float> xMapPosMultiplierCacheV = diff * _xPosIncrV;

        return xMapPosMultiplierCacheV;
    }
}