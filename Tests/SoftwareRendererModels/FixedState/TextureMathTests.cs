using SoftwareRendererModels.FixedState;

namespace Tests.SoftwareRendererModels.FixedState;

// AI Assisted
public class TextureMathTests
{
    [Fact]
    public void EnsureOffsetIsPositive_PowerOfTwoLength()
    {
        Assert.Equal(0, TextureMath.EnsureOffsetIsPositive(16, 0));
        Assert.Equal(5, TextureMath.EnsureOffsetIsPositive(16, 5));
        Assert.Equal(0, TextureMath.EnsureOffsetIsPositive(16, 16));
        Assert.Equal(1, TextureMath.EnsureOffsetIsPositive(16, 17));
        Assert.Equal(15, TextureMath.EnsureOffsetIsPositive(16, -1));
        Assert.Equal(11, TextureMath.EnsureOffsetIsPositive(16, -5));
        Assert.Equal(0, TextureMath.EnsureOffsetIsPositive(16, -16));
    }

    [Fact]
    public void EnsureOffsetIsPositive_NonPowerOfTwoLength()
    {
        Assert.Equal(0, TextureMath.EnsureOffsetIsPositive(12, 0));
        Assert.Equal(5, TextureMath.EnsureOffsetIsPositive(12, 5));
        Assert.Equal(0, TextureMath.EnsureOffsetIsPositive(12, 12));
        Assert.Equal(1, TextureMath.EnsureOffsetIsPositive(12, 13));
        Assert.Equal(11, TextureMath.EnsureOffsetIsPositive(12, -1));
        Assert.Equal(7, TextureMath.EnsureOffsetIsPositive(12, -5));
        Assert.Equal(0, TextureMath.EnsureOffsetIsPositive(12, -12));
    }
}
