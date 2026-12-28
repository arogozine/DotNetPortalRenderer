using System.Runtime.InteropServices;

namespace Benchmark.Benchmarks;

// AI Assisted
// zeroed, cache line aligned memory that a benchmark frees as a whole
internal sealed unsafe class BenchmarkMemory : IDisposable
{
    private readonly List<nint> _blocks = [];

    public T* Allocate<T>(int count) where T : unmanaged
    {
        nuint bytes = (nuint)(count * sizeof(T));
        void* block = NativeMemory.AlignedAlloc(bytes, 64);
        NativeMemory.Clear(block, bytes);
        _blocks.Add((nint)block);

        return (T*)block;
    }

    public void Dispose()
    {
        foreach (nint block in _blocks)
        {
            NativeMemory.AlignedFree((void*)block);
        }

        _blocks.Clear();
    }
}
