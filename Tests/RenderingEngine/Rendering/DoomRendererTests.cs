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
public unsafe class DoomRendererTests
{
    private const float Size = 1024f;

    // 32 unit squares, so that the floor changes colour with the distance
    private static TextureInfoBuilder Checker()
    {
        var pixels = new BGRA[64 * 64];

        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = (i % 64 < 32) ^ (i / 64 < 32) ? BGRA.Red : BGRA.Green;
        }

        TextureInfoBuilder texture = Solid(BGRA.White);
        texture.Texture = new DoomTexture("checker", 64, 64, pixels);
        return texture;
    }

    private static LineBuilder Wall(int id, Vector2 a, Vector2 b) => new()
    {
        Id = id,
        PointA = new LineVector(id * 2, a),
        PointB = new LineVector((id * 2) + 1, b),
        SectorTo = null,
        UpperTexture = null,
        MiddleTexture = Solid(BGRA.White),
        LowerTexture = null,
        UpperShade = 255,
        LowerShade = 255
    };

    private static RenderableSector[] CreateRoom()
    {
        var sector = new SectorBuilder
        {
            Id = 0,
            Settings = MapSectorSettings.None,
            Floor = 0,
            Ceiling = 128,
            FloorTexture = Checker(),
            CeilingTexture = Solid(BGRA.Blue),
            FloorShade = 255,
            CeilingShade = 255
        };

        sector.Walls.Add(Wall(0, new Vector2(Size, Size), new Vector2(Size, 0)));
        sector.Walls.Add(Wall(1, new Vector2(Size, 0), new Vector2(0, 0)));
        sector.Walls.Add(Wall(2, new Vector2(0, 0), new Vector2(0, Size)));
        sector.Walls.Add(Wall(3, new Vector2(0, Size), new Vector2(Size, Size)));

        TexturePropertiesPass.DetermineUntiledTextures([sector]);

        return [GameRenderStateLoader.ParseMapSector(sector.Build())];
    }

    [Theory]
    [InlineData(64, 320)]
    [InlineData(320, 320)]
    [InlineData(320, 200)]
    public void DrawFrame_WindowOfAnyShape_DrawsEveryFloorRowAtItsOwnDistance(int width, int height)
    {
        using var renderer = new DoomRenderer(width, height, new AssetStore(), new TextureStore()) { Sprites = [], Sectors = CreateRoom() };
        var player = new PlayerFrame { Sector = 0, Sin = 0f, Cos = 1f, X = Size / 2, Y = Size / 2, Z = 41f };

        ReadOnlySpan<uint> buffer = new(renderer.DrawFrame(player), width * height);

        bool red = false;
        bool green = false;

        // well below the horizon, where only floor is seen
        for (int y = height * 5 / 8; y < height; y++)
        {
            uint pixel = buffer[(y * width) + (width / 2)];
            red |= Is(pixel, BGRA.Red);
            green |= Is(pixel, BGRA.Green);
        }

        Assert.True(red && green, $"red {red}, green {green}");
    }
}
