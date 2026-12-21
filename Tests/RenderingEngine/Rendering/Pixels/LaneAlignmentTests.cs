using RenderingEngine.Rendering.Pixels;

namespace Tests.RenderingEngine.Rendering.Pixels;

// AI Assisted
public class LaneAlignmentTests
{
    [Theory]
    [InlineData(0, 4, true)]
    [InlineData(4, 4, true)]
    [InlineData(8, 4, true)]
    [InlineData(1, 4, false)]
    [InlineData(2, 4, false)]
    [InlineData(0, 8, true)]
    [InlineData(8, 8, true)]
    [InlineData(16, 8, true)]
    [InlineData(4, 8, false)]
    [InlineData(12, 8, false)]
    [InlineData(7, 8, false)]
    public void IsAligned_ChecksMultipleOfLaneCount(int x, int laneCount, bool expected)
    {
        Assert.Equal(expected, LaneAlignment.IsAligned(x, laneCount));
    }

    [Fact]
    public void IsAligned_FourWideAlignedPositionIsNotEightWideAligned()
    {
        // x=4 is 16-byte aligned for uint lanes but not 32-byte aligned, so a 256-bit aligned load there would fault.
        const int x = 4;
        Assert.True(LaneAlignment.IsAligned(x, 4));
        Assert.False(LaneAlignment.IsAligned(x, 8));
    }
}
