// AI Assisted
using BenchmarkDotNet.Attributes;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Benchmark.Benchmarks;

[DisassemblyDiagnoser]
public unsafe class ClampLoadAlignedVsNonTemporal
{
    private const int Width = 1920;
    private const int PixelHeight = 1080;

    private int* _ceilingStartPtr;
    private int* _floorEndPtr;
    private int* _wallStartPtr;
    private int* _wallEndPtr;

    [GlobalSetup]
    public void Setup()
    {
        nuint alignment = (nuint)Vector<byte>.Count;
        nuint byteCount = (nuint)(Width * sizeof(int));

        _ceilingStartPtr = (int*)NativeMemory.AlignedAlloc(byteCount, alignment);
        _floorEndPtr = (int*)NativeMemory.AlignedAlloc(byteCount, alignment);
        _wallStartPtr = (int*)NativeMemory.AlignedAlloc(byteCount, alignment);
        _wallEndPtr = (int*)NativeMemory.AlignedAlloc(byteCount, alignment);

        var rand = new Random(42);

        for (int i = 0; i < Width; i++)
        {
            _ceilingStartPtr[i] = rand.Next(-10, PixelHeight + 10);
            _floorEndPtr[i] = rand.Next(-10, PixelHeight + 10);
            _wallStartPtr[i] = rand.Next(-10, PixelHeight + 10);
            _wallEndPtr[i] = rand.Next(-10, PixelHeight + 10);
        }
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        NativeMemory.AlignedFree(_ceilingStartPtr);
        NativeMemory.AlignedFree(_floorEndPtr);
        NativeMemory.AlignedFree(_wallStartPtr);
        NativeMemory.AlignedFree(_wallEndPtr);
    }

    [Benchmark(Baseline = true)]
    public void LoadAligned()
    {
        Vector<int> zero = Vector<int>.Zero;
        Vector<int> max = Vector.Create(PixelHeight - 1);

        for (int i = 0; i < Width; i += Vector<int>.Count)
        {
            Vector<int> ceilingStartV = Vector.LoadAligned(&_ceilingStartPtr[i]);
            Vector<int> floorEndV = Vector.LoadAligned(&_floorEndPtr[i]);

            ceilingStartV = Vector.ClampNative(ceilingStartV, zero, max);
            floorEndV = Vector.ClampNative(floorEndV, zero, max);

            Vector<int> wallStartV = Vector.LoadAligned(&_wallStartPtr[i]);
            wallStartV = Vector.ClampNative(wallStartV, ceilingStartV, floorEndV);
            Vector.StoreAligned(wallStartV, &_wallStartPtr[i]);

            Vector<int> wallEndV = Vector.LoadAligned(&_wallEndPtr[i]);
            wallEndV = Vector.ClampNative(wallEndV, ceilingStartV, floorEndV);
            Vector.StoreAligned(wallEndV, &_wallEndPtr[i]);
        }
    }

    [Benchmark]
    public void LoadAlignedNonTemporal()
    {
        Vector<int> zero = Vector<int>.Zero;
        Vector<int> max = Vector.Create(PixelHeight - 1);

        for (int i = 0; i < Width; i += Vector<int>.Count)
        {
            Vector<int> ceilingStartV = Vector.LoadAlignedNonTemporal(&_ceilingStartPtr[i]);
            Vector<int> floorEndV = Vector.LoadAlignedNonTemporal(&_floorEndPtr[i]);

            ceilingStartV = Vector.ClampNative(ceilingStartV, zero, max);
            floorEndV = Vector.ClampNative(floorEndV, zero, max);

            Vector<int> wallStartV = Vector.LoadAlignedNonTemporal(&_wallStartPtr[i]);
            wallStartV = Vector.ClampNative(wallStartV, ceilingStartV, floorEndV);
            Vector.StoreAligned(wallStartV, &_wallStartPtr[i]);

            Vector<int> wallEndV = Vector.LoadAlignedNonTemporal(&_wallEndPtr[i]);
            wallEndV = Vector.ClampNative(wallEndV, ceilingStartV, floorEndV);
            Vector.StoreAligned(wallEndV, &_wallEndPtr[i]);
        }
    }
}
