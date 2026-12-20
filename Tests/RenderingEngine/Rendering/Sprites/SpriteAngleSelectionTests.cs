using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Loading.Common;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Sprites;
using Tests.RenderingEngine.Rendering.Walls;

namespace Tests.RenderingEngine.Rendering.Sprites;

// AI Assisted
public class SpriteAngleSelectionTests
{
    private const float Step = MathF.PI / 4;

    private readonly RenderContext _context = new();
    private int _nextIndex;

    private ref SpriteFrame F(RenderableSprite sprite) => ref _context.SpriteFrames.For(sprite);

    private sealed class TestTexture : GameTexture
    {
        public TestTexture(string name) : base(name, 8, 8)
        {
        }
    }

    // the five tiles of a 5-view sprite, laid out the way the CON loader lays them out
    private static TextureAngle[] FiveViewSprite(GameTexture[] tiles)
    {
        ReadOnlySpan<byte> table = SpriteViewTable.GetTiles(5);
        TextureAngle[] views = new TextureAngle[table.Length];

        for (int i = 0; i < views.Length; i++)
        {
            views[i] = new TextureAngle(i * Step, tiles[table[i] - 1], SpriteViewTable.IsMirrored(5, i));
        }

        return views;
    }

    private static GameTexture[] Tiles(int count) => Enumerable.Range(0, count).Select(static i => (GameTexture)new TestTexture($"tile{i}")).ToArray();

    private static GameTextureInfo Info(GameTexture texture) => new()
    {
        Texture = texture,
        XOffset = 0,
        YOffset = 0,
        Alpha = 1f,
        XScale = null,
        YScale = null,
        Palette = 0,
        RenderingOptions = TextureRenderingOptions.None
    };

    private RenderableBasicSprite AnimatedSprite(Vector2 location, float facing, params TextureAngle[][] frames) => new()
    {
        Index = ++_nextIndex,
        Sprite = new SpriteDefinition
        {
            Id = 1,
            Location = location,
            Angle = 0f,
            Facing = facing,
            Height = 0f,
            Texture = Info(frames[0][0].Texture),
            AnimationAngle = new GameSpriteAnimation { AnimationToAngleToTexture = frames, FrameSeconds = 1f }
        }
    };

    private static PlayerFrame PlayerAt(float x, float y, float animationSeconds = 0f) =>
        new() { Sin = 0f, Cos = 1f, X = x, Y = y, Z = 0f, AnimationSeconds = animationSeconds };

    private void Rotate(RenderableSprite sprite, PlayerFrame player)
    {
        var helper = new SpriteHelper(WallTestFactory.Width, WallTestFactory.Height, new AssetStore(), _context);
        _ = helper.RotateSprites([sprite], player);
    }

    // the player stands 10 units from the sprite, at the given counter-clockwise angle from the +X axis
    private static PlayerFrame PlayerAround(Vector2 sprite, float degrees, float animationSeconds = 0f)
    {
        (float sin, float cos) = MathF.SinCos(degrees * MathF.PI / 180f);
        return PlayerAt(sprite.X + 10 * cos, sprite.Y + 10 * sin, animationSeconds);
    }

    [Fact]
    public void SelectView_AngleJustBeforeTheSeam_WrapsToTheFrontView()
    {
        GameTexture[] tiles = Tiles(5);
        TextureAngle[] views = FiveViewSprite(tiles);

        // 6.2 rad is 0.08 rad from the front but 0.7 rad from the 315 degree view
        TextureAngle selected = SpriteHelper.SelectView(views, 6.2f);

        Assert.Same(tiles[0], selected.Texture);
        Assert.False(selected.Flipped);
    }

    [Fact]
    public void SelectView_AngleJustAfterTheSeam_SelectsTheFrontView()
    {
        GameTexture[] tiles = Tiles(5);

        TextureAngle selected = SpriteHelper.SelectView(FiveViewSprite(tiles), 0.05f);

        Assert.Same(tiles[0], selected.Texture);
    }

    [Fact]
    public void SelectView_LastViewReachedAcrossTheSeam_IsChosenOverTheFirst()
    {
        GameTexture[] tiles = Tiles(5);

        // 330 degrees is 15 degrees from the 315 degree view (a mirrored side view) and 30 degrees from the front
        TextureAngle selected = SpriteHelper.SelectView(FiveViewSprite(tiles), 330f * MathF.PI / 180f);

        Assert.Same(tiles[1], selected.Texture);
        Assert.True(selected.Flipped);
    }

    [Theory]
    [InlineData(0f, 0)]
    [InlineData(45f, 1)]
    [InlineData(90f, 2)]
    [InlineData(135f, 3)]
    [InlineData(180f, 4)]
    [InlineData(225f, 3)]
    [InlineData(270f, 2)]
    [InlineData(315f, 1)]
    public void SelectView_EachViewDirection_SelectsItsTile(float degrees, int expectedTile)
    {
        GameTexture[] tiles = Tiles(5);

        TextureAngle selected = SpriteHelper.SelectView(FiveViewSprite(tiles), degrees * MathF.PI / 180f);

        Assert.Same(tiles[expectedTile], selected.Texture);
    }

    [Theory]
    [InlineData(1, 0.5f, 0f, 0)]
    [InlineData(4, 0.5f, 0f, 0)]
    [InlineData(4, 0.5f, 0.49f, 0)]
    [InlineData(4, 0.5f, 0.5f, 1)]
    [InlineData(4, 0.5f, 1.6f, 3)]
    [InlineData(4, 0.5f, 2.0f, 0)]
    [InlineData(4, 0.5f, 2.6f, 1)]
    [InlineData(4, 0f, 100f, 0)]
    public void SelectFrame_AnimationClock_CyclesThroughFrames(int frameCount, float frameSeconds, float seconds, int expected)
    {
        Assert.Equal(expected, SpriteHelper.SelectFrame(frameCount, frameSeconds, seconds));
    }

    [Fact]
    public void RotateSprites_AnimatedSprite_LeavesTheSharedSpriteUnchanged()
    {
        GameTexture[] tiles = Tiles(5);
        Vector2 location = new(0, 0);
        RenderableBasicSprite sprite = AnimatedSprite(location, 0f, FiveViewSprite(tiles));
        GameTexture original = sprite.Sprite.Texture.Texture;

        Rotate(sprite, PlayerAround(location, 45f));

        Assert.Same(tiles[1], F(sprite).Texture.Texture);
        Assert.Same(original, sprite.Sprite.Texture.Texture);
    }

    [Fact]
    public void RotateSprites_TileSharedByMirroredAndUnmirroredViews_UpdatesTheFlip()
    {
        GameTexture[] tiles = Tiles(5);
        Vector2 location = new(0, 0);
        RenderableBasicSprite sprite = AnimatedSprite(location, 0f, FiveViewSprite(tiles));

        // 45 degrees: front-left view; 315 degrees: the same tile, mirrored
        Rotate(sprite, PlayerAround(location, 45f));
        Assert.Same(tiles[1], F(sprite).Texture.Texture);
        Assert.False(F(sprite).Flipped);

        Rotate(sprite, PlayerAround(location, 315f));
        Assert.Same(tiles[1], F(sprite).Texture.Texture);
        Assert.True(F(sprite).Flipped);

        Rotate(sprite, PlayerAround(location, 45f));
        Assert.False(F(sprite).Flipped);
    }

    [Theory]
    [InlineData(0f, 0f, 0)]
    [InlineData(0f, 90f, 2)]
    [InlineData(90f, 0f, 0)]
    [InlineData(90f, 90f, 2)]
    [InlineData(90f, 180f, 4)]
    [InlineData(90f, 270f, 2)]
    [InlineData(180f, 135f, 3)]
    [InlineData(250f, 315f, 1)]
    public void RotateSprites_SpriteFacing_SelectsTheViewRelativeToItsHeading(float facingDegrees, float degreesFromHeading, int expectedTile)
    {
        GameTexture[] tiles = Tiles(5);
        Vector2 location = new(3, -2);
        RenderableBasicSprite sprite = AnimatedSprite(location, facingDegrees * MathF.PI / 180f, FiveViewSprite(tiles));

        Rotate(sprite, PlayerAround(location, facingDegrees + degreesFromHeading));

        Assert.Same(tiles[expectedTile], F(sprite).Texture.Texture);
    }

    [Fact]
    public void RotateSprites_PlayerInFrontOfTheSprite_SeesTheFrontWhateverTheHeading()
    {
        GameTexture[] tiles = Tiles(5);
        Vector2 location = new(0, 0);

        for (float facing = 0f; facing < 360f; facing += 30f)
        {
            RenderableBasicSprite sprite = AnimatedSprite(location, facing * MathF.PI / 180f, FiveViewSprite(tiles));

            Rotate(sprite, PlayerAround(location, facing));

            Assert.Same(tiles[0], F(sprite).Texture.Texture);
            Assert.False(F(sprite).Flipped);
        }
    }

    [Fact]
    public void RotateSprites_PlayerBehindTheSprite_SeesTheBack()
    {
        GameTexture[] tiles = Tiles(5);
        Vector2 location = new(0, 0);
        RenderableBasicSprite sprite = AnimatedSprite(location, 1.2f, FiveViewSprite(tiles));

        Rotate(sprite, PlayerAround(location, 1.2f * 180f / MathF.PI + 180f));

        Assert.Same(tiles[4], F(sprite).Texture.Texture);
    }

    [Fact]
    public void RotateSprites_AnimationClockAdvances_ShowsTheNextFrame()
    {
        GameTexture[] frameOne = Tiles(5);
        GameTexture[] frameTwo = Tiles(5);
        Vector2 location = new(0, 0);
        RenderableBasicSprite sprite = AnimatedSprite(location, 0f, FiveViewSprite(frameOne), FiveViewSprite(frameTwo));

        Rotate(sprite, PlayerAround(location, 0f, animationSeconds: 0.5f));
        Assert.Same(frameOne[0], F(sprite).Texture.Texture);

        Rotate(sprite, PlayerAround(location, 0f, animationSeconds: 1.5f));
        Assert.Same(frameTwo[0], F(sprite).Texture.Texture);

        Rotate(sprite, PlayerAround(location, 0f, animationSeconds: 2.5f));
        Assert.Same(frameOne[0], F(sprite).Texture.Texture);
    }

    // Build: x grows east, y grows south, angles are 0..2047 clockwise on the map. The engine mirrors x.
    private static int DukeViewIndex(int spriteAngle, int bearingFromCameraToSprite) =>
        ((spriteAngle + 3072 + 128 - bearingFromCameraToSprite) & 2047) >> 8 & 7;

    [Theory]
    [InlineData(0)]
    [InlineData(300)]
    [InlineData(1000)]
    [InlineData(1536)]
    [InlineData(2047)]
    public void RotateSprites_BuildSprite_SelectsTheSameViewAsDukeAnimateSprites(int spriteAngle)
    {
        GameTexture[] tiles = Tiles(5);
        const int spriteX = 40960;
        const int spriteY = -20480;

        Vector2 location = new(-spriteX / 8f, spriteY / 8f);
        float facing = MathF.PI - MathF.PI * (spriteAngle / 1024f);

        for (int cameraAngle = 13; cameraAngle < 2048; cameraAngle += 97)
        {
            // the camera stands 1000 Build units from the sprite, in direction cameraAngle
            double radians = cameraAngle * Math.PI / 1024.0;
            double cameraX = spriteX + 1000 * Math.Cos(radians);
            double cameraY = spriteY + 1000 * Math.Sin(radians);

            int bearingToSprite = (cameraAngle + 1024) & 2047;
            int k = DukeViewIndex(spriteAngle, bearingToSprite);
            int expectedTile = k > 4 ? 8 - k : k;
            bool expectedFlip = k > 4;

            RenderableBasicSprite sprite = AnimatedSprite(location, facing, FiveViewSprite(tiles));
            Rotate(sprite, PlayerAt((float)(-cameraX / 8), (float)(cameraY / 8)));

            Assert.True(tiles[expectedTile] == F(sprite).Texture.Texture && expectedFlip == F(sprite).Flipped,
                $"sprite angle {spriteAngle}, camera at {cameraAngle}: Duke shows tile {expectedTile} (flipped {expectedFlip}), engine tile {sprite.Sprite.Texture.Name} (flipped {F(sprite).Flipped})");
        }
    }
}
