using RenderingEngine.Engine;
using SoftwareRendererModels.RenderState;

namespace Tests.RenderingEngine.Engine;

// AI Assisted
public class SpriteComparerTests
{
    private static SpriteDepthKey Key(float depth, float sortHeight = 0f) => new(depth, sortHeight, null!);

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
        Assert.True(SpriteComparer.Instance.Compare(Key(10f, 8f), Key(10f, 1f)) < 0);
        Assert.True(SpriteComparer.Instance.Compare(Key(10f, 1f), Key(10f, 8f)) > 0);
    }

    [Fact]
    public void Compare_EqualDepthAndHeight_IsEqual()
    {
        Assert.Equal(0, SpriteComparer.Instance.Compare(Key(10f, 2f), Key(10f, 2f)));
    }
}
