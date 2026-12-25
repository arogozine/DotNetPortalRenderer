using static Tests.RenderingEngine.Rendering.Mirrors.MirrorTestFactory;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine;
using RenderingEngine.Loading;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Sprites;

namespace Tests.RenderingEngine.Rendering.Sprites;

// AI Assisted
public class SpriteSectorVisibilityTests
{
    private readonly RenderContext _context = new();

    // three rooms in a row along x: [0, 10], [10, 20] and [20, 30]. The wall y = 0 and y = 10 are solid.
    private static readonly RenderableSector[] Rooms =
    [
        Room(0, 0, null, 1),
        Room(1, 10, 0, 2),
        Room(2, 20, 1, null)
    ];

    private static RenderableSector Room(int id, float x, int? west, int? east) =>
        GameRenderStateLoader.ParseMapSector(CreateMapSector(id,
            CreateLine(id * 4, new Vector2(x, 0), new Vector2(x + 10, 0)),
            CreateLine((id * 4) + 1, new Vector2(x + 10, 0), new Vector2(x + 10, 10), sectorTo: east),
            CreateLine((id * 4) + 2, new Vector2(x + 10, 10), new Vector2(x, 10)),
            CreateLine((id * 4) + 3, new Vector2(x, 10), new Vector2(x, 0), sectorTo: west)));

    private static GameTextureInfo Texture() => new()
    {
        Texture = new TestTexture(),
        XOffset = 0,
        YOffset = 0,
        Alpha = 1f,
        XScale = null,
        YScale = null,
        Palette = 0,
        RenderingOptions = TextureRenderingOptions.None
    };

    // 8 wide
    private static RenderableBasicSprite Basic(Vector2 location) => new()
    {
        Index = 0,
        Sprite = new SpriteDefinition
        {
            Id = 1,
            SectorId = 0,
            Location = location,
            PointA = location - new Vector2(4, 0),
            PointB = location + new Vector2(4, 0),
            Angle = 0f,
            Height = 0f,
            Texture = Texture()
        }
    };

    private static RenderableWallSprite Wall(Vector2 a, Vector2 b) => new()
    {
        Index = 1,
        Sprite = new WallSprite
        {
            Id = 2,
            SectorId = 0,
            Location = (a + b) / 2f,
            PointA = a,
            PointB = b,
            Angle = 0f,
            Height = 0f,
            Texture = Texture()
        }
    };

    private static RenderableFloorSprite Floor(Vector2 min, Vector2 max) => new()
    {
        Index = 2,
        Sprite = new FloorSprite
        {
            Id = 3,
            SectorId = 0,
            Location = (min + max) / 2f,
            PointA = min,
            PointB = new Vector2(max.X, min.Y),
            PointC = new Vector2(min.X, max.Y),
            PointD = max,
            Angle = 0f,
            Height = 0f,
            Texture = Texture()
        }
    };

    private bool IsVisible(RenderableSprite sprite, params int[] rendered) =>
        new SpriteSectorVisibility(_context.SpriteFrames)
            .IsVisible(sprite, Rooms, rendered.ToHashSet(), Vector2.UnitX);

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
        RenderableBasicSprite sprite = Basic(new Vector2(x, 5));
        HashSet<int> rendered = [1];
        SpriteSectorVisibility.Bounds bounds = SpriteSectorVisibility.BoundsOf(Rooms, rendered);
        (float width, _) = sprite.Sprite.Texture.GetScaledDimensions();

        Assert.Equal(expected,
            SpriteSectorVisibility.MayReach(sprite, width, in bounds, rendered, Vector2.UnitX) && IsVisible(sprite, 1));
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
        RenderableBasicSprite sprite = Basic(new Vector2(8, 5));
        sprite.MoveTo(sprite.Location, -1);

        Assert.False(IsVisible(sprite, 1));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Place_MovedSprite_MatchesASpritePlacedThere(int kind)
    {
        Vector2 offset = new(3, 1);
        PlayerFrame player = new() { Sin = 0f, Cos = 1f, X = -5f, Y = 5f, Z = 0f };
        RenderableSprite moved = Create(kind, default);
        RenderableSprite placed = Create(kind, offset);
        RenderContext other = new();

        _ = new SpriteTransform(_context).Place(moved, new SpriteCamera(player));
        moved.MoveTo(moved.Location + offset, 0);
        _ = new SpriteTransform(_context).Place(moved, new SpriteCamera(player));
        _ = new SpriteTransform(other).Place(placed, new SpriteCamera(player));

        SpriteFrame actual = _context.SpriteFrames.For(moved);
        SpriteFrame expected = other.SpriteFrames.For(placed);
        Assert.Equal(expected.PointA, actual.PointA);
        Assert.Equal(expected.PointB, actual.PointB);
        Assert.Equal(expected.R1, actual.R1);
        Assert.Equal(expected.R2, actual.R2);
        Assert.Equal(expected.R3, actual.R3);
        Assert.Equal(expected.R4, actual.R4);

        static RenderableSprite Create(int kind, Vector2 offset) => kind switch
        {
            0 => Basic(new Vector2(4, 5) + offset),
            1 => Wall(new Vector2(4, 3) + offset, new Vector2(4, 7) + offset),
            _ => Floor(new Vector2(3, 3) + offset, new Vector2(5, 7) + offset)
        };
    }

    private sealed class TestTexture : GameTexture
    {
        public TestTexture() : base("test", 8, 8)
        {
        }
    }
}
