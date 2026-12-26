using static Tests.RenderingEngine.Rendering.Mirrors.MirrorTestFactory;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Mirrors;
using RenderingEngine.Rendering.Sprites;
using RenderingEngine.Rendering.Walls;
using Tests.RenderingEngine.Rendering.Walls;

namespace Tests.RenderingEngine.Rendering.Mirrors;

// AI Assisted
public class MirroredSpriteTests
{
    // sin 0, cos 1: a map point (x, y) is seen at screen x = -y with depth x
    private static readonly PlayerFrame Player = WallTestFactory.CreatePlayer();

    private readonly SpriteFrameBuffer _spriteFrames = new();

    private SpriteHelper Helper()
    {
        SpriteHelper helper = new(WallTestFactory.Width, WallTestFactory.Height, new AssetStore(), _spriteFrames,
            new SpriteClipper(WallTestFactory.Width, WallTestFactory.Height, _spriteFrames));

        // one layer without walls, so nothing hides the sprites
        LayerWalls layers = new();
        layers.AddLayer([], []);
        helper.BeginFrame(layers, 0f);

        return helper;
    }

    private SpriteTransform Transform() => new(_spriteFrames);

    private ref SpriteFrame F(RenderableSprite sprite) => ref _spriteFrames.For(sprite);

    private static MirrorView Reflect(float x, MirrorView? parent = null) =>
        new(parent is null ? 1 : 2, parent,
            MirrorView.CreateReflection(new Vector2(x, 0), new Vector2(x, 5), parent?.Transform ?? Matrix3x2.Identity));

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

    // a thing sprite with two views, facing east and west. Starts showing the west tile.
    private static RenderableBasicSprite AnimatedBasicSprite(GameTexture eastTile, GameTexture westTile) => new()
    {
        Index = 2,
        Sprite = new SpriteDefinition
        {
            Id = 2,
            Location = new Vector2(0, 0),
            Angle = 0f,
            Facing = 0f,
            Height = 0f,
            Texture = new GameTextureInfo
            {
                Texture = westTile,
                XOffset = 0,
                YOffset = 0,
                Alpha = 1f,
                XScale = null,
                YScale = null,
                Palette = 0,
                RenderingOptions = TextureRenderingOptions.None
            },
            AnimationAngle = new GameSpriteAnimation
            {
                AnimationToAngleToTexture = [[new TextureAngle(0f, eastTile, false), new TextureAngle(MathF.PI, westTile, false)]],
                FrameSeconds = 1f
            }
        }
    };

    private static RenderableWallSprite WallSprite(int sectorId = 0, Vector2? a = null, Vector2? b = null) => new()
    {
        Index = 1,
        Sprite = new WallSprite
        {
            Id = 1,
            SectorId = sectorId,
            Location = new Vector2(4, 2),
            PointA = a ?? new Vector2(4, 1),
            PointB = b ?? new Vector2(4, 3),
            Angle = 0f,
            Height = 0f,
            Texture = Texture()
        }
    };

    private static RenderableFloorSprite FloorSprite() => new()
    {
        Index = 2,
        Sprite = new FloorSprite
        {
            Id = 2,
            SectorId = 0,
            Location = new Vector2(4, 2),
            PointA = new Vector2(3, 1),
            PointB = new Vector2(3, 3),
            PointC = new Vector2(5, 3),
            PointD = new Vector2(5, 1),
            Angle = 0f,
            Height = 0f,
            Texture = Texture()
        }
    };

    private static RenderableBasicSprite BasicSprite(int id, int sectorId, Vector2 location) => new()
    {
        Index = id,
        Sprite = new SpriteDefinition
        {
            Id = id,
            SectorId = sectorId,
            Location = location,
            Angle = 0f,
            Height = 0f,
            Texture = Texture()
        }
    };

    [Fact]
    public void Place_MirroredWallSprite_ReflectsBothEndsAndFlips()
    {
        RenderableWallSprite sprite = WallSprite();

        RenderableSprite copy = Transform().Place(sprite, new SpriteCamera(Player, Reflect(10)));

        Assert.IsType<RenderableWallSprite>(copy);
        AssertClose(new Vector2(-1, 16), F(copy).R1);
        AssertClose(new Vector2(-3, 16), F(copy).R2);
        Assert.True(F(copy).Flipped);
    }

    // its ends are given right to left, so projecting it turns its mirroring around
    [Fact]
    public void Place_MirroredWallSpriteProjectedInTheMainView_FlipsAsBefore()
    {
        RenderableWallSprite sprite = WallSprite(a: new Vector2(4, 3), b: new Vector2(4, 1));
        SpriteTransform transform = Transform();
        _ = transform.Place(sprite, new SpriteCamera(Player));

        new SpriteProjection(WallTestFactory.Width, WallTestFactory.Height, new AssetStore())
            .CalculateSpritePlane(sprite, ref F(sprite), 0f, 0f);

        Assert.True(F(sprite).Flipped);
        Assert.True(F(transform.Place(sprite, new SpriteCamera(Player, Reflect(10)))).Flipped);
    }

    [Fact]
    public void Place_MirroringChangedByProjection_ReturnsToTheViews()
    {
        RenderableSprite[] sprites = [BasicSprite(4, 0, new Vector2(4, 0)), WallSprite(), FloorSprite()];
        SpriteTransform transform = Transform();
        foreach (RenderableSprite each in sprites)
        {
            _ = transform.Place(each, new SpriteCamera(Player));
        }

        foreach (RenderableSprite sprite in sprites)
        {
            F(sprite).Flipped = true;
        }

        foreach (RenderableSprite each in sprites)
        {
            _ = transform.Place(each, new SpriteCamera(Player));
        }

        Assert.All(sprites, sprite => Assert.False(F(sprite).Flipped));
    }

    // the image starts at the left end on screen, or at the right end when flipped
    [Theory]
    [InlineData(1f, 3f)]
    [InlineData(3f, 1f)]
    public void Place_MirroredProjectedWallSprite_ImageStartsAtTheReflectionOfTheSameEnd(float aY, float bY)
    {
        RenderableWallSprite sprite = WallSprite(a: new Vector2(4, aY), b: new Vector2(4, bY));
        SpriteTransform transform = Transform();
        _ = transform.Place(sprite, new SpriteCamera(Player));
        var projection = new SpriteProjection(WallTestFactory.Width, WallTestFactory.Height, new AssetStore());

        Assert.Equal(ImageStart(sprite), ImageStart(transform.Place(sprite, new SpriteCamera(Player, Reflect(10)))));

        // the end, A or B, that the first column of the image is on
        char ImageStart(RenderableSprite shown)
        {
            ref SpriteFrame frame = ref F(shown);
            Vector2 a = frame.R1;
            projection.CalculateSpritePlane(shown, ref frame, 0f, 0f);

            return (frame.R1 == a) != frame.Flipped ? 'A' : 'B';
        }
    }

    [Fact]
    public void Place_MirroredAnimatedSprite_ShowsTheSideFacingTheReflectedEye()
    {
        var eastTile = new TestTexture();
        var westTile = new TestTexture();
        RenderableBasicSprite sprite = AnimatedBasicSprite(eastTile, westTile);
        PlayerFrame eastOfSprite = new() { Sin = 0f, Cos = 1f, X = 10f, Y = 0f, Z = 0f };

        SpriteTransform transform = Transform();
        _ = transform.Place(sprite, new SpriteCamera(eastOfSprite));

        // a mirror west of the sprite, so it reflects the sprite's west side
        RenderableSprite copy = transform.Place(sprite, new SpriteCamera(eastOfSprite, Reflect(-5)));

        Assert.Same(westTile, F(copy).Texture.Texture);
        Assert.Same(eastTile, F(sprite).Texture.Texture);
        Assert.True(F(copy).Flipped);
    }

    [Fact]
    public void Place_MirroredAnimatedSprite_ReusesTheTextureOfAView()
    {
        RenderableBasicSprite sprite = AnimatedBasicSprite(new TestTexture(), new TestTexture());
        PlayerFrame eastOfSprite = new() { Sin = 0f, Cos = 1f, X = 10f, Y = 0f, Z = 0f };
        SpriteTransform transform = Transform();
        _ = transform.Place(sprite, new SpriteCamera(eastOfSprite));

        GameTextureInfo first = F(transform.Place(sprite, new SpriteCamera(eastOfSprite, Reflect(-5)))).Texture;
        GameTextureInfo second = F(transform.Place(sprite, new SpriteCamera(eastOfSprite, Reflect(-5)))).Texture;

        Assert.Same(first, second);
    }

    [Fact]
    public void Place_MirroredFloorSprite_ReflectsAllFourCorners()
    {
        RenderableFloorSprite sprite = FloorSprite();

        var copy = Assert.IsType<RenderableFloorSprite>(Transform().Place(sprite, new SpriteCamera(Player, Reflect(10))));

        AssertClose(new Vector2(-1, 17), F(copy).R1);
        AssertClose(new Vector2(-3, 17), F(copy).R2);
        AssertClose(new Vector2(-3, 15), F(copy).R3);
        AssertClose(new Vector2(-1, 15), F(copy).R4);
        Assert.True(F(copy).Flipped);
    }

    [Fact]
    public void Place_TwoReflections_ShiftsTheSpriteAndRestoresTheFlip()
    {
        MirrorView second = Reflect(20, Reflect(10));
        RenderableWallSprite sprite = WallSprite();

        RenderableSprite copy = Transform().Place(sprite, new SpriteCamera(Player, second));

        AssertClose(new Vector2(-2, 24), F(copy).Rotated);
        Assert.False(F(copy).Flipped);
    }

    [Fact]
    public void Place_MirroredSprite_LeavesTheOriginalUnchanged()
    {
        RenderableWallSprite sprite = WallSprite();

        RenderableSprite copy = Transform().Place(sprite, new SpriteCamera(Player, Reflect(10)));

        Assert.NotSame(sprite, copy);
        Assert.Same(sprite.Sprite, copy.Sprite);
        Assert.False(F(sprite).Flipped);
        Assert.Equal(new Vector2(4, 1), sprite.Sprite.PointA);
    }

    [Fact]
    public void Place_MirroredAnimatedSprite_CopiesTheViewThatIsShown()
    {
        var eastTile = new TestTexture();
        var westTile = new TestTexture();
        RenderableBasicSprite sprite = AnimatedBasicSprite(eastTile, westTile);
        PlayerFrame eastOfSprite = new() { Sin = 0f, Cos = 1f, X = 10f, Y = 0f, Z = 0f };

        SpriteTransform transform = Transform();
        _ = transform.Place(sprite, new SpriteCamera(eastOfSprite));

        RenderableSprite copy = transform.Place(sprite, new SpriteCamera(eastOfSprite, Reflect(20)));

        Assert.Same(eastTile, F(copy).Texture.Texture);
        Assert.True(F(copy).Length > 0f);
        Assert.Equal(F(sprite).Length, F(copy).Length);
        Assert.Equal(F(sprite).PointA, F(copy).PointA);
        Assert.Equal(F(sprite).PointB, F(copy).PointB);
        Assert.Same(westTile, sprite.Sprite.Texture.Texture);
    }

    [Fact]
    public void AddView_MirroredViewWithoutSectors_ReturnsNothing()
    {
        var helper = Helper();
        RenderableSprite[] sprites = [BasicSprite(1, 0, new Vector2(4, 0))];

        var result = helper.AddView(Player, sprites, [WallTestFactory.CreateSector(0)], new HashSet<int>(), Reflect(10));

        Assert.Empty(result.ToArray());
    }

    [Fact]
    public void AddView_MirroredView_OnlyCopiesSpritesOfTheSectorsInTheView()
    {
        var helper = Helper();
        RenderableSprite[] sprites = [BasicSprite(1, 0, new Vector2(4, 0)), BasicSprite(2, 1, new Vector2(4, 0))];
        RenderableSector[] sectors = [WallTestFactory.CreateSector(0), WallTestFactory.CreateSector(1)];

        var result = helper.AddView(Player, sprites, sectors, new HashSet<int> { 0 }, Reflect(10));

        RenderableSprite copied = Assert.Single(result.ToArray());
        Assert.Equal(0, copied.SectorId);
    }

    private sealed class TestTexture : GameTexture
    {
        public TestTexture() : base("test", 8, 8)
        {
        }
    }
}
