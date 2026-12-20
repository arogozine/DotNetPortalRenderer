using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Sprites;
using Tests.RenderingEngine.Rendering.Walls;

namespace Tests.RenderingEngine.Rendering.Sprites;

// AI Assisted
public class FloorSpritePlaneTests
{
    private readonly RenderContext _context = new();
    private readonly SpriteProjection _projection;
    private int _nextIndex;

    public FloorSpritePlaneTests()
    {
        _projection = new SpriteProjection(WallTestFactory.Width, WallTestFactory.Height, new AssetStore());
    }

    private ref SpriteFrame F(RenderableSprite sprite) => ref _context.SpriteFrames.For(sprite);

    private ref FloorOutline O(RenderableSprite sprite) => ref _context.SpriteFrames.Outline(sprite);

    private RenderableFloorSprite Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, bool oneSided = false, bool fromBelow = false)
    {
        var sprite = new RenderableFloorSprite
        {
            Sprite = new FloorSprite
            {
                Id = 1,
                Location = default,
                Angle = 0f,
                Height = 0f,
                Texture = null!,
                OneSided = oneSided,
                VisibleFromBelow = fromBelow
            },
            Index = ++_nextIndex,
        };

        ref SpriteFrame frame = ref F(sprite);
        frame.R1 = a;
        frame.R2 = b;
        frame.R3 = c;
        frame.R4 = d;

        return sprite;
    }

    // camera space is (side, depth)
    private RenderableFloorSprite Square(float side, float depth, float half, bool oneSided = false, bool fromBelow = false) =>
        Quad(new(side - half, depth - half), new(side + half, depth - half), new(side - half, depth + half), new(side + half, depth + half), oneSided, fromBelow);

    [Fact]
    public void CalculateFloorPlane_QuadInFront_IsVisibleWithColumnRange()
    {
        RenderableFloorSprite sprite = Square(0f, 10f, 2f);

        _projection.CalculateFloorPlane(sprite, ref F(sprite), ref O(sprite), -1f, 0f);

        Assert.True(F(sprite).IntersectsView);
        Assert.InRange(O(sprite).PointCount, 3, FloorOutline.MaxPoints);
        Assert.InRange(F(sprite).XLeft, 0, F(sprite).XRight);
        Assert.InRange(F(sprite).XRight, F(sprite).XLeft, WallTestFactory.Width - 1);
    }

    [Fact]
    public void CalculateFloorPlane_QuadCoveringTheViewWithAllEdgesOutside_IsVisible()
    {
        RenderableFloorSprite sprite = Square(0f, 50f, 1000f);

        _projection.CalculateFloorPlane(sprite, ref F(sprite), ref O(sprite), -1f, 0f);

        Assert.True(F(sprite).IntersectsView);
        Assert.Equal(0, F(sprite).XLeft);
        Assert.Equal(WallTestFactory.Width - 1, F(sprite).XRight);
    }

    [Fact]
    public void CalculateFloorPlane_QuadBehindPlayer_IsNotVisible()
    {
        RenderableFloorSprite sprite = Square(0f, -10f, 2f);

        _projection.CalculateFloorPlane(sprite, ref F(sprite), ref O(sprite), -1f, 0f);

        Assert.False(F(sprite).IntersectsView);
    }

    [Fact]
    public void CalculateFloorPlane_QuadOutsideTheSideOfTheView_IsNotVisible()
    {
        RenderableFloorSprite sprite = Square(100f, 10f, 2f);

        _projection.CalculateFloorPlane(sprite, ref F(sprite), ref O(sprite), -1f, 0f);

        Assert.False(F(sprite).IntersectsView);
    }

    [Fact]
    public void CalculateFloorPlane_QuadAtEyeHeight_IsNotVisible()
    {
        RenderableFloorSprite sprite = Square(0f, 10f, 2f);

        _projection.CalculateFloorPlane(sprite, ref F(sprite), ref O(sprite), 0f, 0f);

        Assert.False(F(sprite).IntersectsView);
    }

    [Fact]
    public void CalculateFloorPlane_StaleVisibilityFromPreviousFrame_IsReset()
    {
        RenderableFloorSprite sprite = Square(0f, 10f, 2f);
        _projection.CalculateFloorPlane(sprite, ref F(sprite), ref O(sprite), -1f, 0f);

        _projection.CalculateFloorPlane(sprite, ref F(sprite), ref O(sprite), 0f, 0f);

        Assert.False(F(sprite).IntersectsView);
        Assert.Equal(0, O(sprite).PointCount);
    }

    [Theory]
    [InlineData(-1f, false, true)]
    [InlineData(1f, false, false)]
    [InlineData(-1f, true, false)]
    [InlineData(1f, true, true)]
    public void CalculateFloorPlane_OneSided_IsVisibleFromTheSelectedSideOnly(float yFloor, bool fromBelow, bool expected)
    {
        RenderableFloorSprite sprite = Square(0f, 10f, 2f, oneSided: true, fromBelow: fromBelow);

        _projection.CalculateFloorPlane(sprite, ref F(sprite), ref O(sprite), yFloor, 0f);

        Assert.Equal(expected, F(sprite).IntersectsView);
    }

    [Theory]
    [InlineData(-1f)]
    [InlineData(1f)]
    public void CalculateFloorPlane_TwoSided_IsVisibleFromBothSides(float yFloor)
    {
        RenderableFloorSprite sprite = Square(0f, 10f, 2f);

        _projection.CalculateFloorPlane(sprite, ref F(sprite), ref O(sprite), yFloor, 0f);

        Assert.True(F(sprite).IntersectsView);
    }
}
