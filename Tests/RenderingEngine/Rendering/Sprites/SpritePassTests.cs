using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using static Tests.RenderingEngine.Rendering.TestMaps;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Loading;
using RenderingEngine.Loading.Common;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Textures;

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

    private static RenderableSprite Billboard(float x, float y, int sector) => GameRenderStateLoader.ParseSprite(new SpriteDefinition
    {
        Id = 1,
        SectorId = sector,
        Location = new Vector2(x, y),
        PointA = new Vector2(x - 32, y),
        PointB = new Vector2(x + 32, y),
        Length = 64,
        Angle = 0f,
        Height = 0f,
        Texture = Red()
    }, 0);

    private static RenderableSprite WallAligned(Vector2 a, Vector2 b, float alpha = 1f) => GameRenderStateLoader.ParseSprite(new WallSprite
    {
        Id = 1,
        SectorId = 0,
        Location = (a + b) / 2,
        PointA = a,
        PointB = b,
        Length = Vector2.Distance(a, b),
        Angle = 0f,
        Height = 0f,
        Texture = Red(alpha),
        TwoSided = true
    }, 0);

    private static RenderableSprite FloorAligned(float near, float far, float left = 96, float alpha = 1f, int sector = 0) => GameRenderStateLoader.ParseSprite(new FloorSprite
    {
        Id = 1,
        SectorId = sector,
        Location = new Vector2((near + far) / 2, left + 32),
        PointA = new Vector2(near, left),
        PointB = new Vector2(near, left + 64),
        PointC = new Vector2(far, left + 64),
        PointD = new Vector2(far, left),
        Angle = 0f,
        Height = 0f,
        Texture = Red(alpha),
        OneSided = false,
        VisibleFromBelow = false
    }, 0);

    private static uint[] Render(RenderableSector[] sectors, RenderableSprite sprite, float x = 64, float y = 128)
    {
        using var renderer = new DoomRenderer(Width, Height, Assets(), new TextureStore()) { Sprites = [sprite], Sectors = sectors };
        var player = new PlayerFrame { Sector = 0, Sin = 0f, Cos = 1f, X = x, Y = y, Z = 41f };

        return new ReadOnlySpan<uint>(renderer.DrawFrame(player), Width * Height).ToArray();
    }

    // the pixels the sprite shows in. Nothing else in these scenes has more red than green.
    private static int[] SpritePixels(uint[] frame) =>
        [.. Enumerable.Range(0, frame.Length).Where(i => new BGRA(frame[i]) is var p && p.R - p.G > 40)];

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
