using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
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
        var assets = new AssetStore();
        assets.Add(_tile.Name, _tile);
        _projection = new SpriteProjection(WallTestFactory.Width, WallTestFactory.Height, assets);
    }

    private static readonly RenderableBasicSprite BasicSprite = new() { Sprite = null!, Index = 0 };
    private static readonly RenderableWallSprite WallSprite = new() { Sprite = null!, Index = 1 };

    private SpriteFrame Project(RenderableSprite sprite, Vector2 r1, Vector2 r2, float yaw = 0f, float? yScale = null, bool flipped = false)
    {
        var frame = new SpriteFrame
        {
            Initialized = true,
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

        _projection.CalculateSpritePlane(sprite, ref frame, Floor, yaw);

        return frame;
    }

    [Fact]
    public void CalculateSpritePlane_InFront_ProjectsColumnsAndRows()
    {
        SpriteFrame frame = Project(BasicSprite, new(-64, 128), new(64, 128));

        Assert.True(frame.IntersectsView);
        Assert.Equal((160, 480), (frame.XLeft, frame.XRight));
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

    [Fact]
    public void CalculateSpritePlane_EndsRightToLeft_AreReordered()
    {
        SpriteFrame frame = Project(BasicSprite, new(64, 128), new(-64, 128));

        Assert.Equal((new Vector2(-64, 128), new Vector2(64, 128)), (frame.R1, frame.R2));
        Assert.Equal((160, 480), (frame.XLeft, frame.XRight));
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
