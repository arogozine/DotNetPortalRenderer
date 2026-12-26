using RenderingEngine.Snapshot;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Rendering.Mirrors;
using RenderingEngine.Rendering.Sprites;
using Tests.RenderingEngine.Rendering.Walls;

namespace Tests.RenderingEngine.Rendering.Sprites;

// AI Assisted
public class SpriteCullerTests
{
    // sin 0, cos 1: a map point (x, y) is seen with depth x
    private static readonly Eye Player = WallTestFactory.CreatePlayer();

    private static bool IsBehind(RenderableSprite sprite, MirrorView? view = null) =>
        SpriteCuller.IsBehind(sprite, new SpriteCamera(Player, 0f, view));

    private static RenderableBasicSprite Basic(float x) => TestSprites.Basic(new Vector2(x, 0));

    private static RenderableWallSprite Wall(float xA, float xB) => TestSprites.Wall(new Vector2(xA, -1), new Vector2(xB, 1));

    private static RenderableFloorSprite Floor(float minX, float maxX) =>
        TestSprites.Floor(new Vector2(minX, -1), new Vector2(minX, 1), new Vector2(maxX, -1), new Vector2(maxX, 1));

    [Theory]
    [InlineData(4f, false)]
    [InlineData(0f, true)]
    [InlineData(-4f, true)]
    public void IsBehind_BasicSprite_GoesByItsLocation(float x, bool expected)
    {
        Assert.Equal(expected, IsBehind(Basic(x)));
    }

    [Theory]
    [InlineData(-4f, -2f, true)]
    [InlineData(-4f, 2f, false)]
    [InlineData(2f, -4f, false)]
    public void IsBehind_WallSprite_NeedsBothEndsBehind(float xA, float xB, bool expected)
    {
        Assert.Equal(expected, IsBehind(Wall(xA, xB)));
    }

    [Theory]
    [InlineData(-5f, -1f, true)]
    [InlineData(-5f, 1f, false)]
    public void IsBehind_FloorSprite_NeedsEveryCornerBehind(float minX, float maxX, bool expected)
    {
        Assert.Equal(expected, IsBehind(Floor(minX, maxX)));
    }

    // a mirrored view reverses the order of the ends, so the same camera space ends show the other side
    [Theory]
    [InlineData(1f, false, true)]
    [InlineData(-1f, false, false)]
    [InlineData(1f, true, false)]
    [InlineData(-1f, true, true)]
    public void IsInView_OneSidedWallSprite_FrontFollowsTheMirroring(float side, bool mirrored, bool expected)
    {
        MirrorView? view = mirrored
            ? new(1, null, MirrorView.CreateReflection(new Vector2(10, 0), new Vector2(10, 5), Matrix3x2.Identity))
            : null;
        SpriteFrame frame = new() { R1 = new Vector2(side, 4), R2 = new Vector2(-side, 4) };

        Assert.Equal(expected, SpriteCuller.IsInView(Wall(4, 4), in frame, new SpriteCamera(Player, 0f, view)));
    }

    [Theory]
    // the mirror at x = 10 shows x as 20 - x
    [InlineData(4f, false)]
    [InlineData(24f, true)]
    public void IsBehind_MirroredView_GoesByTheReflection(float x, bool expected)
    {
        MirrorView view = new(1, null, MirrorView.CreateReflection(new Vector2(10, 0), new Vector2(10, 5), Matrix3x2.Identity));

        Assert.Equal(expected, IsBehind(Basic(x), view));
    }
}
