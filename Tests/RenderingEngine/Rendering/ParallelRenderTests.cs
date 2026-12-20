using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Loading;
using RenderingEngine.Loading.Common;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Textures;

namespace Tests.RenderingEngine.Rendering;

// AI Assisted: a hall whose east wall is two portals leads into two rooms, so depth 1 queues two sectors, one for each render thread
public unsafe class ParallelRenderTests
{
    private const int Width = 320;
    private const int Height = 200;
    private const int CenterRow = Height / 2;
    private const short Lit = 255;

    private static readonly BGRA Cyan = new(255, 255, 0);
    private static readonly BGRA Orange = new(0, 128, 255);

    private static TextureInfoBuilder Solid(BGRA color) => new()
    {
        Texture = new DoomTexture("solid", 64, 64, Enumerable.Repeat(color, 64 * 64).ToArray()),
        XOffset = 0,
        YOffset = 0,
        Alpha = 1f,
        XScale = null,
        YScale = null,
        Palette = 0,
        RenderingOptions = TextureRenderingOptions.None
    };

    private static LineBuilder Wall(int id, Vector2 a, Vector2 b, BGRA color, int? neighbor = null) => new()
    {
        Id = id,
        PointA = new LineVector(id * 2, a),
        PointB = new LineVector((id * 2) + 1, b),
        SectorTo = neighbor,
        UpperTexture = null,
        MiddleTexture = neighbor is null ? Solid(color) : null,
        LowerTexture = null,
        UpperShade = Lit,
        LowerShade = Lit
    };

    private static SectorBuilder Sector(int id, BGRA floor, params LineBuilder[] walls)
    {
        var sector = new SectorBuilder
        {
            Id = id,
            Settings = MapSectorSettings.None,
            Floor = 0,
            Ceiling = 128,
            FloorTexture = Solid(floor),
            CeilingTexture = Solid(BGRA.Blue),
            FloorShade = Lit,
            CeilingShade = Lit
        };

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

        TexturePropertiesPass.DetermineUntiledTextures([hall, lowerRoom, upperRoom]);
        RenderableSector[] sectors =
        [
            GameRenderStateLoader.ParseMapSector(hall.Build()),
            GameRenderStateLoader.ParseMapSector(lowerRoom.Build()),
            GameRenderStateLoader.ParseMapSector(upperRoom.Build())
        ];

        return sectors;
    }

    private static List<uint[]> Render(int frames)
    {
        using var renderer = new DoomRenderer(Width, Height, new AssetStore(), new TextureStore()) { Sprites = [], Sectors = CreateHallWithTwoRooms() };

        var player = new PlayerFrame { Sector = 0, Sin = 0f, Cos = 1f, X = 64f, Y = 128f, Z = 41f };
        var rendered = new List<uint[]>(frames);

        for (int i = 0; i < frames; i++)
        {
            var frame = new uint[Width * Height];
            new ReadOnlySpan<uint>(renderer.DrawFrame(player), frame.Length).CopyTo(frame);
            rendered.Add(frame);
        }

        return rendered;
    }

    // AI Assisted: the rooms are drawn on different threads, so this covers a failure on either one
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void DrawFrame_SectorFails_ThrowsAndRendersCorrectlyOnceRepaired(int room)
    {
        RenderableSector[] sectors = CreateHallWithTwoRooms();
        using var renderer = new DoomRenderer(Width, Height, new AssetStore(), new TextureStore()) { Sprites = [], Sectors = sectors };
        var player = new PlayerFrame { Sector = 0, Sin = 0f, Cos = 1f, X = 64f, Y = 128f, Z = 41f };

        uint[] expected = new ReadOnlySpan<uint>(renderer.DrawFrame(player), Width * Height).ToArray();

        RenderableWall[] walls = sectors[room].Walls;
        RenderableWall backWall = walls[0];
        walls[0] = null!;

        _ = Assert.ThrowsAny<Exception>(() => _ = (nint)renderer.DrawFrame(player));

        walls[0] = backWall;

        Assert.Equal(expected, new ReadOnlySpan<uint>(renderer.DrawFrame(player), Width * Height).ToArray());
    }

    private static bool Is(uint pixel, BGRA color)
    {
        var p = new BGRA(pixel);
        return Math.Abs(p.R - color.R) < 8 && Math.Abs(p.G - color.G) < 8 && Math.Abs(p.B - color.B) < 8;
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
