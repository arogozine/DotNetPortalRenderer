using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Loading;
using RenderingEngine.Loading.Common;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Textures;

namespace Tests.RenderingEngine.Rendering;

// AI Assisted
public unsafe class BottomRowRenderTests
{
    private const int Width = 320;
    private const int Height = 200;
    private const float Size = 256f;
    private const short Lit = 255;

    private static LineBuilder Wall(int id, Vector2 a, Vector2 b) => new()
    {
        Id = id,
        PointA = new LineVector(id * 2, a),
        PointB = new LineVector((id * 2) + 1, b),
        SectorTo = null,
        UpperTexture = null,
        MiddleTexture = Solid(BGRA.White),
        LowerTexture = null,
        UpperShade = Lit,
        LowerShade = Lit
    };

    private static RenderableSector[] CreateRoom()
    {
        var sector = new SectorBuilder
        {
            Id = 0,
            Settings = MapSectorSettings.None,
            Floor = 0,
            Ceiling = 128,
            FloorTexture = Solid(BGRA.Green),
            CeilingTexture = Solid(BGRA.Blue),
            FloorShade = Lit,
            CeilingShade = Lit
        };

        sector.Walls.Add(Wall(0, new Vector2(Size, Size), new Vector2(Size, 0)));
        sector.Walls.Add(Wall(1, new Vector2(Size, 0), new Vector2(0, 0)));
        sector.Walls.Add(Wall(2, new Vector2(0, 0), new Vector2(0, Size)));
        sector.Walls.Add(Wall(3, new Vector2(0, Size), new Vector2(Size, Size)));

        TexturePropertiesPass.DetermineUntiledTextures([sector]);

        return [GameRenderStateLoader.ParseMapSector(sector.Build())];
    }

    [Fact]
    public void Render_SpriteReachingBelowTheScreen_CoversTheBottomRow()
    {
        GameTextureInfo texture = Solid(BGRA.Red).Build();
        Vector2 location = new((Size / 2) + 40, Size / 2);

        RenderableSprite sprite = GameRenderStateLoader.ParseSprite(new SpriteDefinition
        {
            Id = 1,
            SectorId = 0,
            Location = location,
            PointA = location - new Vector2(32, 0),
            PointB = location + new Vector2(32, 0),
            Length = 64,
            Angle = 0f,
            Height = 0f,
            Texture = texture
        }, 0);

        using var renderer = new DoomRenderer(Width, Height, new AssetStore(), new TextureStore()) { Sprites = [sprite], Sectors = CreateRoom() };
        var player = new PlayerFrame { Sector = 0, Sin = 0f, Cos = 1f, X = Size / 2, Y = Size / 2, Z = 41f };

        ReadOnlySpan<uint> buffer = new(renderer.DrawFrame(player), Width * Height);

        Assert.True(Is(buffer[((Height - 1) * Width) + (Width / 2)], BGRA.Red));
    }

    [Fact]
    public void Render_FloorSpriteReachingBelowTheScreen_CoversTheBottomRow()
    {
        GameTextureInfo texture = Solid(BGRA.Red).Build();
        float near = (Size / 2) + 10;
        float far = (Size / 2) + 120;

        RenderableSprite sprite = GameRenderStateLoader.ParseSprite(new FloorSprite
        {
            Id = 1,
            SectorId = 0,
            Location = new Vector2((near + far) / 2, Size / 2),
            PointA = new Vector2(near, (Size / 2) - 64),
            PointB = new Vector2(near, (Size / 2) + 64),
            PointC = new Vector2(far, (Size / 2) + 64),
            PointD = new Vector2(far, (Size / 2) - 64),
            Angle = 0f,
            Height = 0f,
            Texture = texture,
            OneSided = false,
            VisibleFromBelow = false
        }, 0);

        using var renderer = new DoomRenderer(Width, Height, new AssetStore(), new TextureStore()) { Sprites = [sprite], Sectors = CreateRoom() };
        var player = new PlayerFrame { Sector = 0, Sin = 0f, Cos = 1f, X = Size / 2, Y = Size / 2, Z = 41f };

        ReadOnlySpan<uint> buffer = new(renderer.DrawFrame(player), Width * Height);

        Assert.True(Is(buffer[((Height - 1) * Width) + (Width / 2)], BGRA.Red));
    }
}
