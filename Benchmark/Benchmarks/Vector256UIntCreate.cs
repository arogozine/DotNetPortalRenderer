// AI Assisted

using System.Runtime.CompilerServices;
using BenchmarkDotNet.Attributes;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace Benchmark.Benchmarks;

[SkipLocalsInit]
[DisassemblyDiagnoser]
public unsafe class Vector256UIntCreate
{
    private readonly uint[] _values = new uint[Vector256<uint>.Count];

    [GlobalSetup]
    public void Setup()
    {
        var rand = new Random(42);

        for (int i = 0; i < _values.Length; i++)
        {
            _values[i] = (uint)rand.Next();
        }
    }

    [Benchmark(Baseline = true)]
    public Vector256<uint> StackallocLoad()
    {
        uint* stackValues = stackalloc uint[Vector256<uint>.Count];

        for (int i = 0; i < Vector256<uint>.Count; i++)
        {
            stackValues[i] = _values[i];
        }

        return Vector256.Load(stackValues);
    }

    [Benchmark]
    public Vector256<uint> VCreate()
    {
        return Vector256.Create(
            _values[0],
            _values[1],
            _values[2],
            _values[3],
            _values[4],
            _values[5],
            _values[6],
            _values[7]
        );
    }


    [Benchmark]
    public Vector256<uint> ZeroWithElement2()
    {
        Vector128<uint> resultA = Vector128<uint>.Zero;
        Vector128<uint> resultB = Vector128<uint>.Zero;

        resultA = Sse41.Insert(resultA, _values[0], 0);
        resultA = Sse41.Insert(resultA, _values[1], 1);
        resultA = Sse41.Insert(resultA, _values[2], 2);
        resultA = Sse41.Insert(resultA, _values[3], 3);

        resultB = Sse41.Insert(resultB, _values[4], 0);
        resultB = Sse41.Insert(resultB, _values[5], 1);
        resultB = Sse41.Insert(resultB, _values[6], 2);
        resultB = Sse41.Insert(resultB, _values[7], 3);

        return Vector256.Create(resultA, resultB);
    }

    [Benchmark]
    public Vector256<uint> ZeroWithElement()
    {
        Vector256<uint> result = Vector256<uint>.Zero;

        result = result.WithElement(0, _values[0]);
        result = result.WithElement(1, _values[1]);
        result = result.WithElement(2, _values[2]);
        result = result.WithElement(3, _values[3]);
        result = result.WithElement(4, _values[4]);
        result = result.WithElement(5, _values[5]);
        result = result.WithElement(6, _values[6]);
        result = result.WithElement(7, _values[7]);

        /*
        for (int i = 0; i < Vector256<uint>.Count; i++)
        {
            result = result.WithElement(i, values[i]);
        }
        */

        return result;
    }


    [Benchmark]
    public Vector256<uint> ZeroWithElement3()
    {
        Vector256<uint> result = Vector256<uint>.Zero;

        for (int i = 0; i < Vector256<uint>.Count; i++)
        {
            result = result.WithElement(i, _values[i]);

        }

        return result;
    }

    [Benchmark]
    public Vector256<uint> UnsafeAppr()
    {
        Vector256<uint> gatherV = default;
        uint* gather = (uint*) Unsafe.AsPointer(ref gatherV);

        for (int i = 0; i < Vector256<int>.Count; i++)
        {
            gather[i] = _values[i];
        }

        return gatherV;
    }
}
