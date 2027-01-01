using RenderingEngine.Snapshot;
using static Tests.RenderingEngine.Rendering.Mirrors.MirrorTestFactory;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using System.Numerics;
using RenderingEngine.Rendering;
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
    private static readonly Eye Player = WallTestFactory.CreatePlayer();

    private readonly SpriteFrameBuffer _spriteFrames = new();

    private SpriteCollector Collector()
    {
        FrameResources resources = RenderTestHelpers.ResourcesWithoutBuffers(WallTestFactory.Width, WallTestFactory.Height, sprites: _spriteFrames);
        SpriteCollector collector = new(resources, new SpriteClipper(resources));

        // one layer without walls, so nothing hides the sprites
        LayerWalls layers = new();
        layers.AddLayer([]);
        collector.BeginFrame(layers, 0f);

        return collector;
    }

    private SpriteTransform Transform() => new(_spriteFrames, new SpriteViewSelector());

    private ref SpriteFrame F(SpriteInstance sprite) => ref _spriteFrames.For(sprite);

    private static MirrorView Reflect(float x, MirrorView? parent = null) =>
        new(parent is null ? 1 : 2, parent,
            MirrorView.CreateReflection(new Vector2(x, 0), new Vector2(x, 5), parent?.Transform ?? Matrix3x2.Identity));

    // a thing sprite with two views, facing east and west. Starts showing the west tile.
    private static TestSprite AnimatedBasicSprite(GameTexture eastTile, GameTexture westTile) =>
        TestSprites.Basic(Vector2.Zero, id: 2, index: 2, texture: TestSprites.Info(westTile), animation: new GameSpriteAnimation
        {
            AnimationToAngleToTexture = [[new TextureAngle(0f, eastTile, false), new TextureAngle(MathF.PI, westTile, false)]],
            FrameSeconds = 1f
        });

    private static TestSprite WallSprite(Vector2? a = null, Vector2? b = null) =>
        TestSprites.Wall(a ?? new Vector2(4, 1), b ?? new Vector2(4, 3), index: 1);

    private static TestSprite FloorSprite() =>
        TestSprites.Floor(new Vector2(3, 1), new Vector2(3, 3), new Vector2(5, 3), new Vector2(5, 1), id: 2, index: 2);

    private static TestSprite BasicSprite(int id, int sectorId, Vector2 location) =>
        TestSprites.Basic(location, id, index: id, sector: sectorId);

    [Fact]
    public void Place_MirroredWallSprite_ReflectsBothEndsAndFlips()
    {
        TestSprite sprite = WallSprite();

        SpriteInstance copy = Transform().Place(sprite, new SpriteCamera(Player, 0f, Reflect(10)));

        Assert.IsType<MapWallSprite>(F(copy).Sprite);
        AssertClose(new Vector2(-1, 16), F(copy).R1);
        AssertClose(new Vector2(-3, 16), F(copy).R2);
        Assert.True(F(copy).Flipped);
    }

    // its ends are given right to left, so projecting it turns its mirroring around
    [Fact]
    public void Place_MirroredWallSpriteProjectedInTheMainView_FlipsAsBefore()
    {
        TestSprite sprite = WallSprite(a: new Vector2(4, 3), b: new Vector2(4, 1));
        SpriteTransform transform = Transform();
        _ = transform.Place(sprite, new SpriteCamera(Player, 0f));

        new SpriteProjection(WallTestFactory.Width, WallTestFactory.Height)
            .CalculateSpritePlane(ref F(sprite), 0f, 0f);

        Assert.True(F(sprite).Flipped);
        Assert.True(F(transform.Place(sprite, new SpriteCamera(Player, 0f, Reflect(10)))).Flipped);
    }

    [Fact]
    public void Place_MirroringChangedByProjection_ReturnsToTheViews()
    {
        TestSprite[] sprites = [BasicSprite(4, 0, new Vector2(4, 0)), WallSprite(), FloorSprite()];
        SpriteTransform transform = Transform();
        foreach (TestSprite each in sprites)
        {
            _ = transform.Place(each, new SpriteCamera(Player, 0f));
        }

        foreach (TestSprite sprite in sprites)
        {
            F(sprite).Flipped = true;
        }

        foreach (TestSprite each in sprites)
        {
            _ = transform.Place(each, new SpriteCamera(Player, 0f));
        }

        Assert.All(sprites, sprite => Assert.False(F(sprite).Flipped));
    }

    // the image starts at the left end on screen, or at the right end when flipped
    [Theory]
    [InlineData(1f, 3f)]
    [InlineData(3f, 1f)]
    public void Place_MirroredProjectedWallSprite_ImageStartsAtTheReflectionOfTheSameEnd(float aY, float bY)
    {
        TestSprite sprite = WallSprite(a: new Vector2(4, aY), b: new Vector2(4, bY));
        SpriteTransform transform = Transform();
        _ = transform.Place(sprite, new SpriteCamera(Player, 0f));
        var projection = new SpriteProjection(WallTestFactory.Width, WallTestFactory.Height);

        Assert.Equal(ImageStart(sprite), ImageStart(transform.Place(sprite, new SpriteCamera(Player, 0f, Reflect(10)))));

        // the end, A or B, that the first column of the image is on
        char ImageStart(SpriteInstance shown)
        {
            ref SpriteFrame frame = ref F(shown);
            Vector2 a = frame.R1;
            projection.CalculateSpritePlane(ref frame, 0f, 0f);

            return (frame.R1 == a) != frame.Flipped ? 'A' : 'B';
        }
    }

    [Fact]
    public void Place_MirroredAnimatedSprite_ShowsTheSideFacingTheReflectedEye()
    {
        var eastTile = new TestTexture();
        var westTile = new TestTexture();
        TestSprite sprite = AnimatedBasicSprite(eastTile, westTile);
        Eye eastOfSprite = new() { Sin = 0f, Cos = 1f, X = 10f, Y = 0f, Z = 0f };

        SpriteTransform transform = Transform();
        _ = transform.Place(sprite, new SpriteCamera(eastOfSprite, 0f));

        // a mirror west of the sprite, so it reflects the sprite's west side
        SpriteInstance copy = transform.Place(sprite, new SpriteCamera(eastOfSprite, 0f, Reflect(-5)));

        Assert.Same(westTile, F(copy).Texture.Texture);
        Assert.Same(eastTile, F(sprite).Texture.Texture);
        Assert.True(F(copy).Flipped);
    }

    [Fact]
    public void Place_MirroredAnimatedSprite_ReusesTheTextureOfAView()
    {
        TestSprite sprite = AnimatedBasicSprite(new TestTexture(), new TestTexture());
        Eye eastOfSprite = new() { Sin = 0f, Cos = 1f, X = 10f, Y = 0f, Z = 0f };
        SpriteTransform transform = Transform();
        _ = transform.Place(sprite, new SpriteCamera(eastOfSprite, 0f));

        GameTextureInfo first = F(transform.Place(sprite, new SpriteCamera(eastOfSprite, 0f, Reflect(-5)))).Texture;
        GameTextureInfo second = F(transform.Place(sprite, new SpriteCamera(eastOfSprite, 0f, Reflect(-5)))).Texture;

        Assert.Same(first, second);
    }

    [Fact]
    public void Place_MirroredFloorSprite_ReflectsAllFourCorners()
    {
        TestSprite sprite = FloorSprite();

        SpriteInstance copy = Transform().Place(sprite, new SpriteCamera(Player, 0f, Reflect(10)));

        Assert.IsType<MapFloorSprite>(F(copy).Sprite);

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
        TestSprite sprite = WallSprite();

        SpriteInstance copy = Transform().Place(sprite, new SpriteCamera(Player, 0f, second));

        AssertClose(new Vector2(-2, 24), F(copy).Rotated);
        Assert.False(F(copy).Flipped);
    }

    [Fact]
    public void Place_MirroredSprite_LeavesTheOriginalUnchanged()
    {
        TestSprite sprite = WallSprite();

        SpriteInstance copy = Transform().Place(sprite, new SpriteCamera(Player, 0f, Reflect(10)));

        Assert.NotEqual(sprite.Instance, copy);
        Assert.Equal(sprite.Index, copy.StateIndex);
        Assert.Same(sprite.State.Sprite, F(copy).Sprite);
        Assert.False(F(sprite).Flipped);
        Assert.Equal(new Vector2(4, 1), sprite.State.Sprite.PointA);
    }

    [Fact]
    public void Place_MirroredAnimatedSprite_CopiesTheViewThatIsShown()
    {
        var eastTile = new TestTexture();
        var westTile = new TestTexture();
        TestSprite sprite = AnimatedBasicSprite(eastTile, westTile);
        Eye eastOfSprite = new() { Sin = 0f, Cos = 1f, X = 10f, Y = 0f, Z = 0f };

        SpriteTransform transform = Transform();
        _ = transform.Place(sprite, new SpriteCamera(eastOfSprite, 0f));

        SpriteInstance copy = transform.Place(sprite, new SpriteCamera(eastOfSprite, 0f, Reflect(20)));

        Assert.Same(eastTile, F(copy).Texture.Texture);
        Assert.True(F(copy).Length > 0f);
        Assert.Equal(F(sprite).Length, F(copy).Length);
        Assert.Equal(F(sprite).PointA, F(copy).PointA);
        Assert.Equal(F(sprite).PointB, F(copy).PointB);
        Assert.Same(westTile, sprite.State.Sprite.Texture.Texture);
    }

    [Fact]
    public void AddView_MirroredViewWithoutSectors_ReturnsNothing()
    {
        var collector = Collector();
        SpriteState[] sprites = [BasicSprite(1, 0, new Vector2(4, 0))];

        var result = collector.AddView(RenderTestHelpers.FrameOf(Player, TestSectors.Table(WallTestFactory.CreateSector(0)), sprites), new SectorSet(), Reflect(10));

        Assert.Empty(result.ToArray());
    }

    [Fact]
    public void AddView_MirroredView_OnlyCopiesSpritesOfTheSectorsInTheView()
    {
        var collector = Collector();
        SpriteState[] sprites = [BasicSprite(1, 0, new Vector2(4, 0)), BasicSprite(2, 1, new Vector2(4, 0))];
        SectorTable sectors = TestSectors.Table(WallTestFactory.CreateSector(0), WallTestFactory.CreateSector(1));

        var result = collector.AddView(RenderTestHelpers.FrameOf(Player, sectors, sprites), new SectorSet { 0 }, Reflect(10));

        SpriteInstance copied = Assert.Single(result.ToArray());
        Assert.Equal(0, sprites[copied.StateIndex].SectorId);
    }
}
