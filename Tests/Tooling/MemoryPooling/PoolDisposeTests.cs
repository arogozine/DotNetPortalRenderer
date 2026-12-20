using Tooling;

namespace Tests;

// AI Assisted
public class PoolDisposeTests
{
    [Fact]
    public void AlignedMemoryPool_Dispose_ReleasesMemory()
    {
        var pool = AlignedMemoryPool.GeneratePool(16, 3);
        Assert.NotEqual(IntPtr.Zero, pool._ptr);

        pool.Dispose();

        Assert.Equal(IntPtr.Zero, pool._ptr);
    }

    [Fact]
    public void AlignedMemoryPool_DisposeTwice_DoesNotThrow()
    {
        var pool = AlignedMemoryPool.GeneratePool(16, 3);

        pool.Dispose();
        pool.Dispose();
    }

    [Fact]
    public void DynamicAlignedMemoryPool_Dispose_ReleasesEveryBucket()
    {
        var pool = DynamicAlignedMemoryPool.GeneratePool(16, 4);
        Assert.All(pool.Buckets, static ptr => Assert.NotEqual(IntPtr.Zero, ptr));

        pool.Dispose();

        Assert.All(pool.Buckets, static ptr => Assert.Equal(IntPtr.Zero, ptr));
    }

    [Fact]
    public void DynamicAlignedMemoryPool_DisposeTwice_DoesNotThrow()
    {
        var pool = DynamicAlignedMemoryPool.GeneratePool(16, 4);

        pool.Dispose();
        pool.Dispose();
    }

    [Fact]
    public void DynamicAlignedMemoryPool_ReAllocAfterDispose_Throws()
    {
        var pool = DynamicAlignedMemoryPool.GeneratePool(16, 4);
        pool.Dispose();

        _ = Assert.Throws<ObjectDisposedException>(() => pool.ReAlloc(64));

        Assert.All(pool.Buckets, static ptr => Assert.Equal(IntPtr.Zero, ptr));
    }

    [Fact]
    public void DynamicAlignedMemoryPool_ReAllocBeforeDispose_KeepsBucketsUsable()
    {
        var pool = DynamicAlignedMemoryPool.GeneratePool(16, 2);

        pool.ReAlloc(256);
        pool.GetBucket<int>(1).Fill(7);

        Assert.True(pool.GetBucketSize<int>() >= 256);
        Assert.All(pool.GetBucket<int>(1).ToArray(), static v => Assert.Equal(7, v));
        pool.Dispose();
    }

    [Fact]
    public void GeneratePool_AfterAnotherPoolWasFilledAndDisposed_StartsZeroed()
    {
        for (int i = 0; i < 50; i++)
        {
            var dirty = AlignedMemoryPool.GeneratePool(4096, 8);
            dirty.Span.Fill(0xFF);
            dirty.Dispose();

            var dynamicDirty = DynamicAlignedMemoryPool.GeneratePool(4096, 4);
            for (int b = 0; b < 4; b++)
            {
                dynamicDirty.GetBucket<byte>(b).Fill(0xFF);
            }
            dynamicDirty.Dispose();

            var pool = AlignedMemoryPool.GeneratePool(4096, 8);
            var dynamicPool = DynamicAlignedMemoryPool.GeneratePool(4096, 4);

            Assert.All(pool.Span.ToArray(), static v => Assert.Equal(0, v));
            for (int b = 0; b < 4; b++)
            {
                Assert.All(dynamicPool.GetBucket<byte>(b).ToArray(), static v => Assert.Equal(0, v));
            }

            pool.Dispose();
            dynamicPool.Dispose();
        }
    }

    [Fact]
    public void Dispose_ThenFinalizerRuns_DoesNotFreeTwice()
    {
        static void CreateAndDispose()
        {
            AlignedMemoryPool.GeneratePool(16, 3).Dispose();
            DynamicAlignedMemoryPool.GeneratePool(16, 3).Dispose();
        }

        CreateAndDispose();

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }
}
