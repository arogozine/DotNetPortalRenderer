using RenderingEngine.Snapshot;
using static Tests.RenderingEngine.Rendering.Mirrors.MirrorTestFactory;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using System.Numerics;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Sprites;

namespace Tests.RenderingEngine.Rendering.Sprites;

// AI Assisted
public class SpriteSectorVisibilityTests
{
    private readonly SpriteFrameBuffer _spriteFrames = new();

    // three rooms in a row along x: [0, 10], [10, 20] and [20, 30]. The wall y = 0 and y = 10 are solid.
    private static readonly MapSector[] Rooms =
    [
        Room(0, 0, null, 1),
        Room(1, 10, 0, 2),
        Room(2, 20, 1, null)
    ];

    private static MapSector Room(int id, float x, int? west, int? east) =>
        CreateMapSector(id,
            CreateLine(id * 4, new Vector2(x, 0), new Vector2(x + 10, 0)),
            CreateLine((id * 4) + 1, new Vector2(x + 10, 0), new Vector2(x + 10, 10), sectorTo: east),
            CreateLine((id * 4) + 2, new Vector2(x + 10, 10), new Vector2(x, 10)),
            CreateLine((id * 4) + 3, new Vector2(x, 10), new Vector2(x, 0), sectorTo: west));

    // 8 wide
    private static TestSprite Basic(Vector2 location) => TestSprites.Basic(location, halfWidth: 4);

    private static TestSprite Wall(Vector2 a, Vector2 b) => TestSprites.Wall(a, b, id: 2, index: 1);

    private static TestSprite Floor(Vector2 min, Vector2 max) =>
        TestSprites.Floor(min, new Vector2(max.X, min.Y), new Vector2(min.X, max.Y), max, id: 3, index: 2);

    private static SectorSet SetOf(int[] ids)
    {
        SectorSet set = [];

        foreach (int id in ids)
        {
            set.Add(id);
        }

        return set;
    }

    private bool IsVisible(SpriteState sprite, params int[] rendered) =>
        new SpriteSectorVisibility()
            .IsVisible(in sprite, new SpriteFrame { Sprite = sprite.Sprite, Texture = sprite.Sprite.Texture }, Rooms, SetOf(rendered), Vector2.UnitX);

    [Fact]
    public void IsVisible_OriginSectorRendered_IsVisible()
    {
        Assert.True(IsVisible(Basic(new Vector2(2, 5)), 0));
    }

    [Theory]
    [InlineData(8f, true)]
    [InlineData(5f, false)]
    public void IsVisible_BasicSpriteNearAPortal_IsVisibleWhenItReachesThrough(float x, bool expected)
    {
        Assert.Equal(expected, IsVisible(Basic(new Vector2(x, 5)), 1));
    }

    [Theory]
    [InlineData(9, true)]
    [InlineData(2, false)]
    public void MayReachThenIsVisible_SpriteOutsideTheRenderedSectors_IsKeptOnlyWhenItReachesThem(float x, bool expected)
    {
        SpriteState sprite = Basic(new Vector2(x, 5));
        SectorSet rendered = [1];
        SpriteSectorVisibility.Bounds bounds = SpriteSectorVisibility.BoundsOf(Rooms, rendered);
        (float width, _) = sprite.Sprite.Texture.GetScaledDimensions();

        Assert.Equal(expected,
            SpriteSectorVisibility.MayReach(in sprite, width, in bounds, rendered, Vector2.UnitX) && IsVisible(sprite, 1));
    }

    [Fact]
    public void IsVisible_WallSpriteOverTwoPortals_ReachesTheThirdRoom()
    {
        Assert.True(IsVisible(Wall(new Vector2(5, 5), new Vector2(25, 5)), 2));
    }

    [Fact]
    public void IsVisible_WallSpriteShortOfTheSecondPortal_DoesNotReachTheThirdRoom()
    {
        Assert.False(IsVisible(Wall(new Vector2(5, 5), new Vector2(15, 5)), 2));
    }

    [Fact]
    public void IsVisible_WallSpriteThroughASolidWall_IsNotVisibleThere()
    {
        Assert.False(IsVisible(Wall(new Vector2(5, 5), new Vector2(5, 15)), 1));
    }

    [Fact]
    public void IsVisible_FloorSpriteOverAPortal_IsVisibleInTheNeighbor()
    {
        Assert.True(IsVisible(Floor(new Vector2(8, 2), new Vector2(12, 8)), 1));
    }

    [Fact]
    public void IsVisible_PortalWhollyUnderAFloorSprite_IsVisibleInTheNeighbor()
    {
        Assert.True(IsVisible(Floor(new Vector2(8, -2), new Vector2(12, 12)), 1));
    }

    [Fact]
    public void IsVisible_SpriteWithoutSector_IsNotVisible()
    {
        SpriteState sprite = Basic(new Vector2(8, 5));

        Assert.False(IsVisible(sprite with { SectorId = -1 }, 1));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Place_MovedSprite_MatchesASpritePlacedThere(int kind)
    {
        Vector2 offset = new(3, 1);
        Eye player = RenderTestHelpers.PlayerAt(-5f, 5f, 0f);
        TestSprite moved = Create(kind, default);
        TestSprite placed = Create(kind, offset);
        SpriteFrameBuffer other = new();

        _ = new SpriteTransform(_spriteFrames, new SpriteViewSelector()).Place(moved, new SpriteCamera(player, 0f));
        moved = moved with { State = moved.State with { Location = moved.State.Location + offset } };
        _ = new SpriteTransform(_spriteFrames, new SpriteViewSelector()).Place(moved, new SpriteCamera(player, 0f));
        _ = new SpriteTransform(other, new SpriteViewSelector()).Place(placed, new SpriteCamera(player, 0f));

        SpriteFrame actual = _spriteFrames.For(moved);
        SpriteFrame expected = other.For(placed);
        Assert.Equal(expected.PointA, actual.PointA);
        Assert.Equal(expected.PointB, actual.PointB);
        Assert.Equal(expected.R1, actual.R1);
        Assert.Equal(expected.R2, actual.R2);
        Assert.Equal(expected.R3, actual.R3);
        Assert.Equal(expected.R4, actual.R4);

        static TestSprite Create(int kind, Vector2 offset) => kind switch
        {
            0 => Basic(new Vector2(4, 5) + offset),
            1 => Wall(new Vector2(4, 3) + offset, new Vector2(4, 7) + offset),
            _ => Floor(new Vector2(3, 3) + offset, new Vector2(5, 7) + offset)
        };
    }
}
