using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using static Tests.RenderingEngine.Rendering.TestMaps;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using System.Numerics;
using Loading.Common;
using RenderingEngine.Simulation;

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

    private static MapData CreateRoom()
    {
        SectorBuilder sector = EmptySector(floor: Checker());

        sector.Walls.Add(Wall(0, new Vector2(Size, Size), new Vector2(Size, 0), Solid(BGRA.White)));
        sector.Walls.Add(Wall(1, new Vector2(Size, 0), new Vector2(0, 0), Solid(BGRA.White)));
        sector.Walls.Add(Wall(2, new Vector2(0, 0), new Vector2(0, Size), Solid(BGRA.White)));
        sector.Walls.Add(Wall(3, new Vector2(0, Size), new Vector2(Size, Size), Solid(BGRA.White)));

        return Map(sector);
    }

    [Theory]
    [InlineData(64, 320)]
    [InlineData(320, 320)]
    [InlineData(320, 200)]
    public void DrawFrame_WindowOfAnyShape_DrawsEveryFloorRowAtItsOwnDistance(int width, int height)
    {
        using var renderer = CreateDoomRenderer(width, height, CreateRoom());
        var player = PlayerAt(Size / 2, Size / 2);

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

    // the state is read every frame, and a wall with a shade of its own does not follow the sector
    [Theory]
    [InlineData(null, true)]
    [InlineData((short)255, false)]
    public void DrawFrame_WallShadeOfTheSectorChanges_ShowsOnWallsWithoutTheirOwn(short? ownShade, bool changes)
    {
        const int width = 320;
        const int height = 200;

        SectorBuilder room = Polygon(0, new(Size, Size), new(Size, 0), new(0, 0), new(0, Size));
        room.Walls[0].UpperShade = ownShade;
        MapData map = Map(room);
        using var renderer = CreateDoomRenderer(width, height, map);

        var world = new WorldState(map);

        uint lit = MiddlePixel();
        world.SetSector(0, world.Sector(0) with { WallShade = 64 });
        uint dark = MiddlePixel();

        Assert.Equal(changes, lit != dark);

        uint MiddlePixel() => ((uint*)renderer.DrawFrame(PlayerAt(Size / 2, Size / 2), world))[(height / 2 * width) + (width / 2)];
    }
}
