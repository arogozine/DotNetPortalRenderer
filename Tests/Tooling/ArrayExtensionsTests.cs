using Tooling;

namespace Tests;

// AI Assisted
public class ArrayExtensionsTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(4)]
    public void EnsureCapacityUnclearedSpan_LongEnough_KeepsTheArray(int size)
    {
        int[] array = [1, 2, 3, 4];
        int[] original = array;

        ReadOnlySpan<int> span = Array.EnsureCapacityUnclearedSpan(ref array, size);

        Assert.Same(original, array);
        Assert.Equal(size, span.Length);
        Assert.Equal(original.AsSpan(0, size), span);
    }

    [Theory]
    [InlineData(5, 8)]
    [InlineData(8, 8)]
    [InlineData(9, 16)]
    public void EnsureCapacityUnclearedSpan_TooShort_GrowsToAPowerOfTwo(int size, int capacity)
    {
        int[] array = [1, 2, 3, 4];

        ReadOnlySpan<int> span = Array.EnsureCapacityUnclearedSpan(ref array, size);

        Assert.Equal(capacity, array.Length);
        Assert.Equal(size, span.Length);
        Assert.Equal([1, 2, 3, 4], array[..4]);
    }

    [Fact]
    public void EnsureCapacityUnclearedSpan_ReturnsTheStartOfTheArray()
    {
        int[] array = [];

        Span<int> span = Array.EnsureCapacityUnclearedSpan(ref array, 3);
        span[2] = 7;

        Assert.Equal(7, array[2]);
    }

    [Fact]
    public void EnsureCapacityUnclearedSpan_NegativeSize_Throws()
    {
        int[] array = new int[4];

        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = Array.EnsureCapacityUnclearedSpan(ref array, -1); });
    }
}
