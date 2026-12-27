using RenderingEngine.Rendering;

namespace Tests.RenderingEngine.Rendering;

// AI Assisted
public class SectorSetTests
{
    [Fact]
    public void Add_KeepsEachIdOnceInTheOrderAdded()
    {
        SectorSet set = [];

        Assert.True(set.Add(5));
        Assert.True(set.Add(100));
        Assert.False(set.Add(5));

        Assert.Equal(2, set.Count);
        Assert.Equal([5, 100], set.Ids.ToArray());
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1000)]
    public void Contains_IdNeverAdded_IsFalse(int id)
    {
        SectorSet set = [3];

        Assert.False(set.Contains(id));
    }

    [Fact]
    public void Clear_EmptiesTheSet()
    {
        SectorSet set = [1, 2];

        set.Clear();

        Assert.Equal(0, set.Count);
        Assert.False(set.Contains(1));
        Assert.True(set.Add(2));
        Assert.Equal([2], set.Ids.ToArray());
    }
}
