using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using static Tests.RenderingEngine.Rendering.TestMaps;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Loading.Common;

namespace Tests.RenderingEngine.Rendering;

// AI Assisted
// a hall whose east wall is two portals leads into two rooms, so depth 1 queues two sectors, one for each render thread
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
    internal static RenderableSector[] CreateHallWithTwoRooms()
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

    private static List<uint[]> Render(int frames)
    {
        using var renderer = CreateDoomRenderer(Width, Height, CreateHallWithTwoRooms());

        var player = PlayerAt(64f, 128f);
        var rendered = new List<uint[]>(frames);

        for (int i = 0; i < frames; i++)
        {
            var frame = new uint[Width * Height];
            new ReadOnlySpan<uint>(renderer.DrawFrame(player), frame.Length).CopyTo(frame);
            rendered.Add(frame);
        }

        return rendered;
    }

    // the rooms are drawn on different threads, so this covers a failure on either one
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void DrawFrame_SectorFails_ThrowsAndRendersCorrectlyOnceRepaired(int room)
    {
        RenderableSector[] sectors = CreateHallWithTwoRooms();
        using var renderer = CreateDoomRenderer(Width, Height, sectors);
        var player = PlayerAt(64f, 128f);

        uint[] expected = new ReadOnlySpan<uint>(renderer.DrawFrame(player), Width * Height).ToArray();

        RenderableWall[] walls = sectors[room].Walls;
        RenderableWall backWall = walls[0];
        walls[0] = null!;

        _ = Assert.ThrowsAny<Exception>(() => _ = (nint)renderer.DrawFrame(player));

        walls[0] = backWall;

        Assert.Equal(expected, new ReadOnlySpan<uint>(renderer.DrawFrame(player), Width * Height).ToArray());
    }

    [Fact]
    public void Render_TwoRoomsOnSeparateThreads_DrawsBothBackWalls()
    {
        uint[] frame = Render(frames: 1)[0];

        uint[] centerRow = frame[(CenterRow * Width)..((CenterRow + 1) * Width)];

        Assert.Contains(centerRow, pixel => Is(pixel, Cyan));
        Assert.Contains(centerRow, pixel => Is(pixel, Orange));
    }

    [Fact]
    public void Render_TwoRoomsOnSeparateThreads_EveryFrameMatchesTheFirst()
    {
        List<uint[]> frames = Render(frames: 60);

        for (int i = 1; i < frames.Count; i++)
        {
            Assert.True(frames[0].AsSpan().SequenceEqual(frames[i]), $"frame {i} differs from frame 0");
        }
    }
}
