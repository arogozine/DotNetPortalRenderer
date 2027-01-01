using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using static Tests.RenderingEngine.Rendering.TestMaps;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using System.Numerics;
using Loading.Common;
using RenderingEngine;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Textures;
using RenderingEngine.Simulation;
using RenderingEngine.Snapshot;

namespace Tests.RenderingEngine.Rendering;

// AI Assisted
// a hall whose east wall is two portals leads into two rooms. Seen from the middle of the hall, each is in its own half
// of the screen, so each is drawn by another strip.
public unsafe class ParallelRenderTests
{
    private const int Width = 320;
    private const int Height = 200;
    private const int CenterRow = Height / 2;

    private static readonly BGRA Cyan = new(255, 255, 0);
    private static readonly BGRA Orange = new(0, 128, 255);

    private static LineBuilder Wall(int id, Vector2 a, Vector2 b, BGRA color, int? neighbor = null) =>
        TestMaps.Wall(id, a, b, neighbor is null ? Solid(color) : null, neighbor);

    private static SectorBuilder Sector(int id, BGRA floor, params LineBuilder[] walls)
    {
        SectorBuilder sector = EmptySector(id, Solid(floor));

        foreach (LineBuilder wall in walls)
        {
            sector.Walls.Add(wall);
        }

        return sector;
    }

    /// <summary>
    /// Walls run clockwise. The hall (sector 0) opens east into sector 1 (y 0..128, cyan back wall) and sector 2 (y 128..256, orange back wall).
    /// </summary>
    internal static MapData CreateHallWithTwoRooms()
    {
        SectorBuilder hall = Sector(0, BGRA.Green,
            Wall(0, new Vector2(256, 256), new Vector2(256, 128), BGRA.White, neighbor: 2),
            Wall(1, new Vector2(256, 128), new Vector2(256, 0), BGRA.White, neighbor: 1),
            Wall(2, new Vector2(256, 0), new Vector2(0, 0), BGRA.Yellow),
            Wall(3, new Vector2(0, 0), new Vector2(0, 256), BGRA.Yellow),
            Wall(4, new Vector2(0, 256), new Vector2(256, 256), BGRA.Yellow));

        SectorBuilder lowerRoom = Sector(1, BGRA.Green,
            Wall(5, new Vector2(512, 128), new Vector2(512, 0), Cyan),
            Wall(6, new Vector2(512, 0), new Vector2(256, 0), BGRA.Yellow),
            Wall(7, new Vector2(256, 0), new Vector2(256, 128), BGRA.White, neighbor: 0),
            Wall(8, new Vector2(256, 128), new Vector2(512, 128), BGRA.Yellow));

        SectorBuilder upperRoom = Sector(2, BGRA.Green,
            Wall(9, new Vector2(512, 256), new Vector2(512, 128), Orange),
            Wall(10, new Vector2(512, 128), new Vector2(256, 128), BGRA.Yellow),
            Wall(11, new Vector2(256, 128), new Vector2(256, 256), BGRA.White, neighbor: 0),
            Wall(12, new Vector2(256, 256), new Vector2(512, 256), BGRA.Yellow));

        return Map(hall, lowerRoom, upperRoom);
    }

    private static StripRenderer CreateRenderer(MapData map) =>
        new(GameResourceType.Doom, map, new TextureStore(), Width, Height);

    private static uint[] Draw(StripRenderer renderer, MapData map)
    {
        var world = new WorldState(map);
        var snapshot = new FrameSnapshot { Eye = PlayerAt(64f, 128f) };
        snapshot.CopyStates(world.Sectors, world.Sprites);

        new Span<uint>(renderer.Buffer, Width * Height).Clear();

        return new ReadOnlySpan<uint>(renderer.DrawFrame(snapshot), Width * Height).ToArray();
    }

    private static List<uint[]> Render(int frames)
    {
        MapData map = CreateHallWithTwoRooms();
        using StripRenderer renderer = CreateRenderer(map);

        return [.. Enumerable.Range(0, frames).Select(_ => Draw(renderer, map))];
    }

    private static uint[] Columns(uint[] frame, ColumnRange range) =>
        [.. frame.Chunk(Width).SelectMany(row => row[range.From..range.To])];

    // the rooms are drawn by different strips, so this covers a failure in either one
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void DrawFrame_SectorFails_FinishesTheOtherStripAndRendersCorrectlyOnceRepaired(int room)
    {
        MapData map = CreateHallWithTwoRooms();
        using StripRenderer renderer = CreateRenderer(map);
        uint[] expected = Draw(renderer, map);

        BGRA colour = room == 1 ? Cyan : Orange;
        ColumnRange[] strips = [StripRenderer.StripOf(Width, 2, 0), StripRenderer.StripOf(Width, 2, 1)];
        ColumnRange working = Assert.Single(strips, strip => !Columns(expected, strip).Any(pixel => Is(pixel, colour)));

        MapWall[] walls = map.Sectors[room].Walls;
        MapWall backWall = walls[0];
        walls[0] = null!;

        _ = Assert.ThrowsAny<Exception>(() => _ = Draw(renderer, map));
        Assert.Equal(Columns(expected, working), Columns(new ReadOnlySpan<uint>(renderer.Buffer, Width * Height).ToArray(), working));

        walls[0] = backWall;

        Assert.Equal(expected, Draw(renderer, map));
    }

    [Fact]
    public void Render_TwoRoomsInSeparateStrips_DrawsBothBackWalls()
    {
        uint[] frame = Render(frames: 1)[0];

        uint[] centerRow = frame[(CenterRow * Width)..((CenterRow + 1) * Width)];

        Assert.Contains(centerRow, pixel => Is(pixel, Cyan));
        Assert.Contains(centerRow, pixel => Is(pixel, Orange));
    }

    [Fact]
    public void Render_TwoRoomsInSeparateStrips_EveryFrameMatchesTheFirst()
    {
        List<uint[]> frames = Render(frames: 60);

        for (int i = 1; i < frames.Count; i++)
        {
            Assert.True(frames[0].AsSpan().SequenceEqual(frames[i]), $"frame {i} differs from frame 0");
        }
    }
}
