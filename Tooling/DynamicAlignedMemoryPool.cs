using System.Numerics;

namespace Tooling;

// AI Assisted
public unsafe class DynamicAlignedMemoryPool : IDisposable
{
    public int BucketSizeInBytes => _bucketSizeInBytes;

    public int NumberOfBuckets => Buckets.Length;

    internal int _bucketSizeInBytes;
    internal int _byteCount;
    internal int _rem;

    internal IntPtr[] Buckets;

    private bool _disposed;

    private DynamicAlignedMemoryPool(int bucketSize, int numberOfBuckets)
    {
        // Alignment is the widest vector load used (see MemoryAlignment)
        // We then ensure that bucketSize lands on an aligned boundary
        // so that all buckets are aligned at start

        bucketSize *= sizeof(int);
        int alignment = MemoryAlignment.Bytes;

        _rem = (alignment - 1) & bucketSize;
        _rem = (alignment - 1) & (alignment - _rem);

        bucketSize += _rem;
        _byteCount = bucketSize;

        Buckets = new IntPtr[numberOfBuckets];
        for (int i = 0; i < Buckets.Length; i++)
        {
            Buckets[i] = (IntPtr)NativeMemory.AlignedAlloc((nuint)_byteCount, (nuint)alignment);
            NativeMemory.Clear((void*)Buckets[i], (nuint)_byteCount);  // same reason as AlignedMemoryPool
        }

        this._bucketSizeInBytes = bucketSize;
    }

    public void ReAlloc(int bucketSize)
    {
        // reallocating a freed bucket would allocate new memory that nothing frees
        ObjectDisposedException.ThrowIf(_disposed, this);

        // Alignment is the widest vector load used (see MemoryAlignment)
        // We then ensure that bucketSize lands on an aligned boundary
        // so that all buckets are aligned at start

        // Alignment is the widest vector load used (see MemoryAlignment)
        // We then ensure that bucketSize lands on an aligned boundary
        // so that all buckets are aligned at start

        bucketSize *= sizeof(int);
        int alignment = MemoryAlignment.Bytes;

        _rem = (alignment - 1) & bucketSize;
        _rem = (alignment - 1) & (alignment - _rem);

        bucketSize += _rem;
        _byteCount = bucketSize;

        for (int i = 0; i < Buckets.Length; i++)
        {
            Buckets[i] = (IntPtr)NativeMemory.AlignedRealloc((void*)Buckets[i], (nuint)_byteCount, (nuint)alignment);
        }

        this._bucketSizeInBytes = bucketSize;
    }

    public int GetBucketSize<T>()
        where T : unmanaged
    {
        return _bucketSizeInBytes / sizeof(T);
    }

    public Span<T> GetBucket<T>(int bucket)
        where T : unmanaged
    {
        byte* ptr = (byte*)Buckets[bucket];
        return MemoryMarshal.Cast<byte, T>(new Span<byte>(ptr, _bucketSizeInBytes));
    }

    public ref T GetBucketRef<T>(int bucket)
        where T : unmanaged
    {
        byte* ptr = (byte*)Buckets[bucket];

        return ref Unsafe.AsRef<T>((T*)ptr);
    }

    public void* GetBucketPtr(int bucket)
    {
        return (byte*)Buckets[bucket];
    }

    public T* GetBucketPtr<T>(int bucket)
        where T : unmanaged
    {
        return (T*)GetBucketPtr(bucket);
    }

    public void ClearBuckets(params ReadOnlySpan<int> buckets)
    {
        for (int i = 0; i < buckets.Length; i++)
        {
            GetBucket<byte>(buckets[i]).Clear();
        }
    }

    public static DynamicAlignedMemoryPool GeneratePool(int bucketSize, int numberOfBuckets)
    {
        return new DynamicAlignedMemoryPool(bucketSize, numberOfBuckets);
    }

    // frees the memory now instead of when the finalizer runs. The pool must not be used afterwards.
    public void Dispose()
    {
        Free();
        GC.SuppressFinalize(this);
    }

    ~DynamicAlignedMemoryPool()
    {
        Free();
    }

    private void Free()
    {
        _disposed = true;

        for (int i = 0; i < Buckets.Length; i++)
        {
            IntPtr ptr = Interlocked.Exchange(ref Buckets[i], IntPtr.Zero);

            if (ptr != IntPtr.Zero)
            {
                NativeMemory.AlignedFree((void*)ptr);
            }
        }
    }
}
