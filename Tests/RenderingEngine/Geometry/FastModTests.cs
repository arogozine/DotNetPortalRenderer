using RenderingEngine.Geometry;

namespace Tests.RenderingEngine.Geometry;

// AI Assisted
public class FastModTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(24)]
    [InlineData(320)]
    [InlineData(65535)]
    [InlineData(int.MaxValue)]
    public void Remainder_MatchesTheOperator(int divisor)
    {
        FastMod mod = new(divisor);
        Random random = new(divisor);
        int[] edges = [int.MinValue, int.MinValue + 1, -divisor, -1, 0, 1, divisor - 1, divisor, int.MaxValue];

        foreach (int value in edges.Concat(Enumerable.Range(0, 10_000).Select(_ => random.Next(int.MinValue, int.MaxValue))))
        {
            Assert.Equal(value % divisor, mod.Remainder(value));
        }
    }
}
