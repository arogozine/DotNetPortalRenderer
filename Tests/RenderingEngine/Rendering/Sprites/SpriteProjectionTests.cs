using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using System.Numerics;
using RenderingEngine.Rendering.Sprites;
using Tests.RenderingEngine.Rendering.Walls;

namespace Tests.RenderingEngine.Rendering.Sprites;

// AI Assisted
// the camera is at the origin looking along +Y, so a point is (side, depth)
public class SpriteProjectionTests
{
    private const float Floor = -64f;

    private readonly GameTexture _tile = new TestTexture();
    private readonly SpriteProjection _projection;

    public SpriteProjectionTests()
    {
        _projection = new SpriteProjection(WallTestFactory.Width, WallTestFactory.Height);
    }

    private static readonly MapSprite BasicSprite = TestSprites.Basic(default).State.Sprite;
    private static readonly MapSprite WallSprite = TestSprites.Wall(default, default).State.Sprite;

    private SpriteFrame Project(MapSprite sprite, Vector2 r1, Vector2 r2, float yaw = 0f, float? yScale = null, bool flipped = false)
    {
        var frame = new SpriteFrame
        {
            Sprite = sprite,
            Texture = new GameTextureInfo
            {
                Texture = _tile,
                XOffset = 0,
                YOffset = 0,
                Alpha = 1f,
                XScale = null,
                YScale = yScale,
                Palette = 0,
                RenderingOptions = TextureRenderingOptions.None
            },
            R1 = r1,
            R2 = r2,
            Flipped = flipped
        };

        _projection.CalculateSpritePlane(ref frame, Floor, yaw);

        return frame;
    }

    [Fact]
    public void CalculateSpritePlane_InFront_ProjectsColumnsAndRows()
    {
        SpriteFrame frame = Project(BasicSprite, new(-64, 128), new(64, 128));

        Assert.True(frame.IntersectsView);
        Assert.Equal((160, 479), (frame.XLeft, frame.XRight));
        Assert.Equal((250, 400), (frame.YLeftCeil, frame.YLeftFloor));
        Assert.Equal((250, 400), (frame.YRightCeil, frame.YRightFloor));
    }

    [Fact]
    public void CalculateSpritePlane_YScale_StretchesUpwardFromTheFloor()
    {
        SpriteFrame frame = Project(BasicSprite, new(-64, 128), new(64, 128), yScale: 2f);

        Assert.Equal((100, 400), (frame.YLeftCeil, frame.YLeftFloor));
    }

    [Fact]
    public void CalculateSpritePlane_Yaw_ShiftsTheRows()
    {
        SpriteFrame frame = Project(BasicSprite, new(-64, 128), new(64, 128), yaw: 0.25f);

        Assert.Equal((350, 500), (frame.YLeftCeil, frame.YLeftFloor));
    }

    [Fact]
    public void CalculateSpritePlane_OneEndBehind_ClipsToTheScreenEdge()
    {
        SpriteFrame frame = Project(WallSprite, new(256, -128), new(0, 128));

        Assert.True(frame.IntersectsView);
        Assert.Equal((320, WallTestFactory.Width - 1), (frame.XLeft, frame.XRight));
    }

    [Fact]
    public void CalculateSpritePlane_CrossingBothViewEdges_CoversTheScreen()
    {
        SpriteFrame frame = Project(WallSprite, new(192, -16), new(-192, 64));

        Assert.True(frame.IntersectsView);
        Assert.Equal((0, WallTestFactory.Width - 1), (frame.XLeft, frame.XRight));
    }

    [Fact]
    public void CalculateSpritePlane_Behind_IsNotVisible()
    {
        SpriteFrame frame = Project(WallSprite, new(-16, -64), new(16, -64));

        Assert.False(frame.IntersectsView);
    }

    [Fact]
    public void CalculateSpritePlane_EdgeOn_IsNotVisible()
    {
        SpriteFrame frame = Project(WallSprite, new(0, 64), new(0, 128));

        Assert.False(frame.IntersectsView);
    }

    // at depth 320 a unit is a column wide, and column 320 looks along side 0
    [Theory]
    [InlineData(-0.3f, 0.4f, 320, 320)]
    [InlineData(-0.3f, 1.4f, 320, 321)]
    [InlineData(-400f, -319.5f, 0, 0)]
    [InlineData(318.5f, 400f, 639, 639)]
    public void CalculateSpritePlane_CoversTheColumnsWhoseRayCrossesIt(float side1, float side2, int left, int right)
    {
        foreach (MapSprite sprite in new[] { BasicSprite, WallSprite })
        {
            SpriteFrame frame = Project(sprite, new(side1, 320), new(side2, 320));

            Assert.True(frame.IntersectsView);
            Assert.Equal((left, right), (frame.XLeft, frame.XRight));
        }
    }

    [Theory]
    [InlineData(0.2f, 0.8f)]
    [InlineData(-321f, -320.5f)]
    [InlineData(319.2f, 400f)]
    [InlineData(320.5f, 321f)]
    public void CalculateSpritePlane_CrossedByNoRay_IsNotVisible(float side1, float side2)
    {
        Assert.False(Project(BasicSprite, new(side1, 320), new(side2, 320)).IntersectsView);
        Assert.False(Project(WallSprite, new(side1, 320), new(side2, 320)).IntersectsView);
    }

    [Fact]
    public void CalculateSpritePlane_EndsRightToLeft_AreReordered()
    {
        SpriteFrame frame = Project(BasicSprite, new(64, 128), new(-64, 128));

        Assert.Equal((new Vector2(-64, 128), new Vector2(64, 128)), (frame.R1, frame.R2));
        Assert.Equal((160, 479), (frame.XLeft, frame.XRight));
    }

    [Theory]
    [InlineData(-64, 64, true)]
    [InlineData(64, -64, false)]
    public void CalculateSpritePlane_WallSprite_FlipFollowsTheEndOrder(float side1, float side2, bool expected)
    {
        SpriteFrame frame = Project(WallSprite, new(side1, 128), new(side2, 128));

        Assert.Equal(expected, frame.Flipped);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CalculateSpritePlane_BasicSprite_KeepsItsFlip(bool flipped)
    {
        SpriteFrame frame = Project(BasicSprite, new(64, 128), new(-64, 128), flipped: flipped);

        Assert.Equal(flipped, frame.Flipped);
    }

    private sealed class TestTexture : GameTexture
    {
        public TestTexture() : base("test", 32, 48)
        {
        }
    }
}
