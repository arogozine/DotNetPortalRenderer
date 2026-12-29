using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using static Tests.RenderingEngine.Rendering.TestMaps;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using System.Numerics;
using Loading.Common;

namespace Tests.RenderingEngine.Rendering.Sprites;

// AI Assisted
// what may hide a sprite and what may not. The player looks along +X.
public unsafe class SpritePassTests
{
    private const int Width = 320;
    private const int Height = 200;

    private static GameTextureInfo Red(float alpha = 1f)
    {
        TextureInfoBuilder texture = Solid(BGRA.Red);
        texture.Alpha = alpha;
        return texture.Build();
    }

    private static TestSprite Billboard(float x, float y, int sector) =>
        TestSprites.Basic(new Vector2(x, y), sector: sector, halfWidth: 32, texture: Red());

    private static TestSprite WallAligned(Vector2 a, Vector2 b, float alpha = 1f) =>
        TestSprites.Wall(a, b, texture: Red(alpha), twoSided: true);

    private static TestSprite FloorAligned(float near, float far, float left = 96, float alpha = 1f, int sector = 0) =>
        TestSprites.Floor(new Vector2(near, left), new Vector2(near, left + 64), new Vector2(far, left + 64), new Vector2(far, left),
            sector: sector, texture: Red(alpha));

    private static uint[] Render(MapData map, SpriteState sprite, float x = 64, float y = 128)
    {
        using var renderer = CreateDoomRenderer(Width, Height, map, [sprite]);
        var player = PlayerAt(x, y);

        return new ReadOnlySpan<uint>(renderer.DrawFrame(player), Width * Height).ToArray();
    }

    // the pixels the sprite shows in. Nothing else in these scenes has more red than green.
    private static int[] SpritePixels(uint[] frame) =>
        [.. Enumerable.Range(0, frame.Length).Where(i => new BGRA(frame[i]) is var p && p.R - p.G > 40)];

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DrawSprite_StateThatIsNotVisible_IsNotDrawn(bool visible)
    {
        SpriteState sprite = Billboard(150, 128, 0);

        Assert.Equal(visible, SpritePixels(Render(Room(512), sprite with { Visible = visible })).Length > 0);
    }

    // green at the sides and red in the middle, so it also shows which part of the tile is drawn
    [Theory]
    [InlineData("face")]
    [InlineData("wall")]
    [InlineData("edge-on wall")]
    public void DrawSprite_CrossedByOneRay_ShowsThatPartOfItsTile(string kind)
    {
        TextureInfoBuilder tile = Solid(BGRA.Red);
        tile.Texture = new DoomTexture("striped", 64, 64,
            [.. Enumerable.Range(0, 64 * 64).Select(static i => i % 64 is >= 16 and < 48 ? BGRA.Red : BGRA.Green)]);
        tile.XScale = 0.005f;
        GameTextureInfo texture = tile.Build();

        TestSprite sprite = kind switch
        {
            "face" => TestSprites.Basic(new Vector2(150, 128f), halfWidth: 0.16f, texture: texture),
            "wall" => TestSprites.Wall(new Vector2(150, 127.84f), new Vector2(150, 128.16f), texture: texture, twoSided: true),
            _ => TestSprites.Wall(new Vector2(140, 127.9f), new Vector2(160, 128.1f), texture: texture, twoSided: true)
        };

        int[] pixels = SpritePixels(Render(Room(512), sprite));

        Assert.InRange(pixels.Length, 90, 150);
        _ = Assert.Single(pixels.Select(static i => i % Width).Distinct());
    }

    [Theory]
    [InlineData(150, true)]
    [InlineData(300, false)]
    public void DrawSprite_BehindAPillarOfItsOwnSector_IsHidden(float x, bool visible)
    {
        Assert.Equal(visible, SpritePixels(Render(RoomWithPillar(), Billboard(x, 128, 0))).Length > 0);
    }

    [Theory]
    [InlineData(320, 40, true)]
    [InlineData(448, 96, false)]
    public void DrawSprite_AroundACornerOfItsOwnSector_IsHidden(float x, float y, bool visible)
    {
        Assert.Equal(visible, SpritePixels(Render(CornerRoom(), Billboard(x, y, 0), y: 240)).Length > 0);
    }

    [Theory]
    [InlineData(128, true)]
    [InlineData(4, false)]
    public void DrawSprite_BehindTheWallBesideADoorway_IsHidden(float y, bool visible)
    {
        Assert.Equal(visible, SpritePixels(Render(TwoRooms(), Billboard(320, y, 1))).Length > 0);
    }

    [Theory]
    [InlineData(64, 128)]
    [InlineData(400, 128)]
    [InlineData(64, 30)]
    [InlineData(64, 230)]
    [InlineData(300, 200)]
    public void DrawSprite_WallSpriteFlatOnItsWall_IsDrawnInEveryColumn(float x, float y)
    {
        int[] flush = SpritePixels(Render(Room(512), WallAligned(new(512, 96), new(512, 160)), x, y));
        int[] inFront = SpritePixels(Render(Room(512), WallAligned(new(511, 96), new(511, 160)), x, y));

        Assert.NotEmpty(inFront);
        Assert.InRange(flush.Length, inFront.Length * 0.95f, inFront.Length * 1.05f);
    }

    [Theory]
    [InlineData(512.3f, true)]
    [InlineData(516f, false)]
    public void DrawSprite_WallSpriteBehindItsWall_IsDrawnOnlyWhenBarelyBehind(float x, bool visible)
    {
        Assert.Equal(visible, SpritePixels(Render(Room(512), WallAligned(new(x, 96), new(x, 160)))).Length > 0);
    }

    [Fact]
    public void DrawSprite_BehindThePlayer_IsSeenInAMirrorOnly()
    {
        Assert.NotEmpty(SpritePixels(Render(MirrorRoom(), Billboard(20, 128, 0))));
        Assert.Empty(SpritePixels(Render(Room(512), Billboard(20, 128, 0))));
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(0.5f)]
    public void DrawSprite_ReachingThroughAPortal_LooksAsItDoesWithoutThePortal(float alpha)
    {
        Vector2 a = new(232, 104);
        Vector2 b = new(280, 152);

        uint[] split = Render(TwoRooms(), WallAligned(a, b, alpha));
        uint[] whole = Render(Room(512), WallAligned(a, b, alpha));

        int[] pixels = SpritePixels(whole);

        Assert.NotEmpty(pixels);
        Assert.Equal(pixels, SpritePixels(split));
        Assert.All(pixels, i => Assert.Equal(whole[i], split[i]));
    }

    [Fact]
    public void DrawSprite_FloorSpriteRunningIntoAWall_EndsAtTheWall()
    {
        int[] cut = SpritePixels(Render(Room(256), FloorAligned(180, 320)));
        int[] ending = SpritePixels(Render(Room(256), FloorAligned(180, 256)));

        Assert.NotEmpty(ending);
        Assert.NotEmpty(cut);
        // the last row at the foot of the wall may differ
        Assert.InRange(cut.Min() / Width, (ending.Min() / Width) - 1, (ending.Min() / Width) + 1);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(0.5f)]
    public void DrawSprite_FloorSpriteReachingThroughAPortal_LooksAsItDoesWithoutThePortal(float alpha)
    {
        uint[] split = Render(TwoRooms(), FloorAligned(200, 320, alpha: alpha));
        uint[] whole = Render(Room(512), FloorAligned(200, 320, alpha: alpha));

        int[] pixels = SpritePixels(whole);

        Assert.NotEmpty(pixels);
        Assert.Equal(pixels, SpritePixels(split));
    }

    [Theory]
    [InlineData(96, true)]
    [InlineData(-28, false)]
    public void DrawSprite_FloorSpriteBehindTheWallBesideADoorway_IsHidden(float left, bool visible)
    {
        Assert.Equal(visible, SpritePixels(Render(TwoRooms(), FloorAligned(300, 340, left, sector: 1))).Length > 0);
    }

    [Theory]
    [InlineData(150, 190, true)]
    [InlineData(300, 340, false)]
    public void DrawSprite_FloorSpriteBehindAPillarOfItsOwnSector_IsHidden(float near, float far, bool visible)
    {
        Assert.Equal(visible, SpritePixels(Render(RoomWithPillar(), FloorAligned(near, far))).Length > 0);
    }
}
