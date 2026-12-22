using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Sprites;

namespace Tests.RenderingEngine.Rendering.Sprites;

// AI Assisted
// camera space: x across, y is the depth. Heights are relative to the eye.
public class SpriteDepthSorterTests
{
    private readonly SpriteDepthSorter _sorter = new(new SpriteFrameBuffer());

    private static SpriteOrderKey Upright(int id, Vector2 a, Vector2 b, float bottom = -40f, float top = 10f) => new()
    {
        Sprite = Sprite(id),
        Id = id,
        Depth = (a.Y + b.Y) / 2f,
        Bottom = bottom,
        Top = top,
        A = a,
        B = b,
        XLeft = 0,
        XRight = 100
    };

    private static SpriteOrderKey Facing(int id, float x, float depth, float bottom = -40f, float top = 10f) =>
        Upright(id, new Vector2(x - 8f, depth), new Vector2(x + 8f, depth), bottom, top);

    private static SpriteOrderKey Flat(int id, float depth, float height) => new()
    {
        Sprite = Sprite(id),
        Id = id,
        IsFlat = true,
        Depth = depth,
        Bottom = height,
        Top = height,
        XLeft = 0,
        XRight = 100
    };

    private static RenderableBasicSprite Sprite(int id) => new()
    {
        Sprite = new SpriteDefinition { Id = id, Location = default, Angle = 0f, Height = 0f, Texture = null! }
    };

    private int[] Order(params SpriteOrderKey[] keys)
    {
        var sprites = new RenderableSprite[keys.Length];
        _sorter.Order(keys, sprites);
        return [.. sprites.Select(s => s.Id)];
    }

    [Fact]
    public void Order_FacingSprites_AreDrawnFarToNear()
    {
        Assert.Equal([2, 3, 1], Order(Facing(1, 0, 50), Facing(2, 0, 200), Facing(3, 0, 100)));
    }

    [Fact]
    public void Order_SpriteStandingBehindTheCentreOfAFloorSprite_IsDrawnAfterIt()
    {
        Assert.Equal([1, 2], Order(Flat(1, 100, -40f), Facing(2, 0, 120)));
    }

    [Fact]
    public void Order_SpriteBelowARaisedFloorSprite_IsDrawnBeforeIt()
    {
        // the floor sprite is below the eye, and the other sprite is below the floor sprite
        Assert.Equal([2, 1], Order(Flat(1, 100, -10f), Facing(2, 0, 80, -60f, -20f)));
    }

    [Fact]
    public void Order_SpriteHangingUnderAFloorSpriteAboveTheEye_IsDrawnAfterIt()
    {
        Assert.Equal([1, 2], Order(Flat(1, 100, 40f), Facing(2, 0, 120, 0f, 30f)));
    }

    [Fact]
    public void Order_FloorSpritesBelowTheEye_LowerOneIsDrawnFirst()
    {
        Assert.Equal([1, 2], Order(Flat(1, 50, -40f), Flat(2, 100, -20f)));
    }

    [Theory]
    // in front of the slanted line, though farther than its centre
    [InlineData(30f, 110f, new[] { 1, 2 })]
    // behind the slanted line, though nearer than its centre
    [InlineData(-30f, 90f, new[] { 2, 1 })]
    public void Order_SpriteBesideASlantedWallSprite_FollowsTheSideOfItsLine(float x, float depth, int[] expected)
    {
        SpriteOrderKey wall = Upright(1, new Vector2(-50, 60), new Vector2(50, 140));

        Assert.Equal(expected, Order(wall, Facing(2, x, depth)));
    }

    [Fact]
    public void Order_SpritesThatShareNoColumns_KeepTheDepthOrder()
    {
        SpriteOrderKey floor = Flat(1, 100, -40f) with { XRight = 10 };
        SpriteOrderKey standing = Facing(2, 0, 120) with { XLeft = 20 };

        Assert.Equal([2, 1], Order(floor, standing));
    }

    [Fact]
    public void Order_EqualDepthAndHeight_DoesNotDependOnTheInputOrder()
    {
        Assert.Equal([1, 2, 3], Order(Facing(3, 0, 50), Facing(1, 0, 50), Facing(2, 0, 50)));
        Assert.Equal([1, 2, 3], Order(Facing(2, 0, 50), Facing(3, 0, 50), Facing(1, 0, 50)));
    }

    [Fact]
    public void Order_SpritesThatCoverEachOtherInACycle_BreaksTheCycleAtTheFarthest()
    {
        SpriteOrderKey far = Upright(3, new Vector2(0, 100), new Vector2(-30, 190));
        SpriteOrderKey middle = Upright(2, new Vector2(30, 80), new Vector2(50, 130));
        SpriteOrderKey near = Upright(1, new Vector2(-10, 40), new Vector2(-60, 150));

        Assert.Equal(1, SpriteOcclusion.Order(far, middle));
        Assert.Equal(1, SpriteOcclusion.Order(middle, near));
        Assert.Equal(-1, SpriteOcclusion.Order(far, near));

        Assert.Equal([3, 1, 2], Order(far, middle, near));
    }

    [Fact]
    public void Order_MoreThanSixtyFourSprites_AppliesConstraintsAcrossWords()
    {
        SpriteOrderKey[] keys =
        [
            Flat(0, 1, -40f),
            .. Enumerable.Range(1, 100).Select(i => Facing(i, 0, 1 + i))
        ];

        Assert.Equal(Enumerable.Range(1, 100).Reverse().Prepend(0), Order(keys));
    }
}
