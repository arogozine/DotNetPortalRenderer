using RenderingEngine.Rendering.Sprites;

namespace Tests.RenderingEngine.Rendering.Sprites;

// AI Assisted
public class SpriteComparerTests
{
    private static SpriteOrderKey Key(float depth, float bottom = 0f, int id = 0) =>
        new() { Depth = depth, Bottom = bottom, Id = id };

    [Fact]
    public void Compare_FartherSprite_IsDrawnFirst()
    {
        Assert.True(SpriteComparer.Instance.Compare(Key(20f), Key(10f)) < 0);
        Assert.True(SpriteComparer.Instance.Compare(Key(10f), Key(20f)) > 0);
    }

    [Fact]
    public void Compare_CentreBehindThePlayer_IsNearest()
    {
        Assert.True(SpriteComparer.Instance.Compare(Key(-5f, 1f), Key(1f)) > 0);
    }

    [Fact]
    public void Compare_EqualDepth_SpriteClosestToEyeHeightIsDrawnLast()
    {
        Assert.True(SpriteComparer.Instance.Compare(Key(10f, -8f), Key(10f, 1f)) < 0);
        Assert.True(SpriteComparer.Instance.Compare(Key(10f, 1f), Key(10f, -8f)) > 0);
    }

    [Fact]
    public void Compare_EqualDepthAndHeight_IsOrderedById()
    {
        Assert.True(SpriteComparer.Instance.Compare(Key(10f, 2f, 1), Key(10f, 2f, 2)) < 0);
        Assert.True(SpriteComparer.Instance.Compare(Key(10f, 2f, 2), Key(10f, 2f, 1)) > 0);
    }
}
