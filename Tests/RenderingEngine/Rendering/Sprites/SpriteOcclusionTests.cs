using System.Numerics;
using RenderingEngine.Rendering.Sprites;

namespace Tests.RenderingEngine.Rendering.Sprites;

// AI Assisted
// camera space: x across, y is the depth. The eye is at the origin and sees |x| <= depth.
public class SpriteOcclusionTests
{
    private static SpriteOrderKey Upright(float ax, float ay, float bx, float by) =>
        new() { A = new Vector2(ax, ay), B = new Vector2(bx, by), Bottom = -40f, Top = 10f };

    private static SpriteOrderKey Flat() => new() { IsFlat = true, Bottom = -40f, Top = -40f };

    private static void AssertOrder(int expected, SpriteOrderKey a, SpriteOrderKey b)
    {
        Assert.Equal(expected, SpriteOcclusion.Order(a, b));
        Assert.Equal(-expected, SpriteOcclusion.Order(b, a));
    }

    private static void AssertDepthOrder(int expected, SpriteOrderKey a, SpriteOrderKey b)
    {
        Assert.Equal(expected, SpriteOcclusion.OrderByDepth(a, b));
        Assert.Equal(-expected, SpriteOcclusion.OrderByDepth(b, a));
    }

    [Fact]
    public void Order_LinesThatCrossOutsideTheView_IgnoresTheCrossing()
    {
        // the segments cross at x = 60, depth 50, right of the view
        AssertOrder(1, Upright(-20, 50, 80, 50), Upright(0, 100, 90, 25));
    }

    [Fact]
    public void Order_LinesThatCrossBesideTheSharedColumns_IgnoresTheCrossing()
    {
        // they cross at x = 30, depth 50, and the first sprite ends at x = 0 on screen
        AssertOrder(1, Upright(-40, 50, 0, 50), Upright(-60, 140, 45, 35));
    }

    [Fact]
    public void Order_OtherSpriteRunningBehindTheEye_IsJudgedByWhatIsSeen()
    {
        // the part behind the eye is on the near side of the line
        AssertOrder(1, Upright(-20, 20, 20, 20), Upright(-15, 105, 121, -108));
    }

    [Fact]
    public void Order_LinesThatCrossInTheSharedColumns_HaveNoGeometricOrder()
    {
        AssertOrder(0, Upright(-20, 100, 20, 100), Upright(-10, 120, 10, 80));
    }

    [Theory]
    // mostly farther than the first sprite
    [InlineData(-30f, 140f, 10f, 90f, 1)]
    // mostly nearer
    [InlineData(-30f, 110f, 10f, 60f, -1)]
    public void OrderByDepth_CrossingSprites_FollowsTheDepthInTheMiddleOfTheSharedColumns(
        float ax, float ay, float bx, float by, int expected)
    {
        SpriteOrderKey level = Upright(-40, 100, 40, 100);
        SpriteOrderKey slanted = Upright(ax, ay, bx, by);

        AssertOrder(0, level, slanted);
        AssertDepthOrder(expected, level, slanted);
    }

    [Fact]
    public void OrderByDepth_SpritesOnOneLine_HasNoOrder()
    {
        AssertDepthOrder(0, Upright(-20, 100, 20, 100), Upright(0, 100, 40, 100));
    }

    [Fact]
    public void OrderByDepth_SpritesThatShareNoRays_HasNoOrder()
    {
        AssertDepthOrder(0, Upright(-40, 100, -20, 100), Upright(20, 50, 40, 50));
    }

    [Fact]
    public void OrderByDepth_SpriteSeenEdgeOn_HasNoOrder()
    {
        AssertDepthOrder(0, Upright(-20, 100, 20, 100), Upright(0, 60, 0, 120));
    }

    [Fact]
    public void OrderByDepth_FloorSprite_HasNoOrder()
    {
        AssertDepthOrder(0, Flat(), Upright(-20, 100, 20, 100));
    }
}
