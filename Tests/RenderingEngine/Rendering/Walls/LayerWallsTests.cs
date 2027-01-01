using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using static Tests.RenderingEngine.Rendering.TestMaps;
using SoftwareRendererModels.Map;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Textures;
using RenderingEngine.Rendering.Walls;

namespace Tests.RenderingEngine.Rendering.Walls;

// AI Assisted
public unsafe class LayerWallsTests
{
    private const int Width = 320;
    private const int Height = 200;

    private static DoomRenderer Draw(MapData map)
    {
        var renderer = CreateDoomRenderer(Width, Height, map);
        var player = PlayerAt(64, 128);

        _ = renderer.DrawFrame(player);

        return renderer;
    }

    private static List<int> Columns(scoped ReadOnlySpan<LayerWall> walls, bool? solid = null)
    {
        List<int> columns = [];

        foreach (LayerWall wall in walls)
        {
            if (solid is null || wall.Solid == solid)
            {
                columns.AddRange(Enumerable.Range(wall.XLeft, wall.XRight - wall.XLeft + 1));
            }
        }

        columns.Sort();
        return columns;
    }

    [Fact]
    public void AddLayer_RoomSeenThroughADoorway_RecordsEveryColumnOfEachLayerOnce()
    {
        using DoomRenderer renderer = Draw(TwoRooms());
        LayerWalls layers = renderer.LayerWalls;

        Assert.Equal(2, layers.LayerCount);
        Assert.Equal(Enumerable.Range(0, Width), Columns(layers[0]));

        List<int> doorway = Columns(layers[0], solid: false);

        Assert.NotEmpty(doorway);
        Assert.Equal(doorway, Columns(layers[1]));
        Assert.Equal(doorway, Columns(layers[1], solid: true));
    }

    [Theory]
    [InlineData(0, Width)]
    [InlineData(0, 160)]
    [InlineData(96, 224)]
    [InlineData(160, Width)]
    public void DrawFrame_Strip_ClosesTheColumnsOutsideItInTheFirstLayer(int from, int to)
    {
        var strip = new ColumnRange(from, to);
        using var renderer = new DoomRenderer(Width, Height, new TextureStore(), strip) { Map = TwoRooms() };

        _ = renderer.DrawFrame(PlayerAt(64, 128));

        LayerWalls layers = renderer.LayerWalls;

        Assert.Equal(Enumerable.Range(0, Width), Columns(layers[0]));
        Assert.Equal(Enumerable.Range(0, Width).Where(x => !strip.Contains(x)), Columns(layers[0].ToArray().Where(static w => w.ViewId < 0).ToArray(), solid: true));

        for (int depth = 1; depth < layers.LayerCount; depth++)
        {
            Assert.All(Columns(layers[depth]), x => Assert.True(strip.Contains(x)));
        }
    }

    [Fact]
    public void CloseInLastLayer_ClosesOnlyTheWallStartingThereInTheLastLayer()
    {
        static LayerWall Open(int left) => LayerWall.FromLine(left, left + 9, new(-1, 5), new(1, 5), false, 0);

        LayerWalls layers = new();
        layers.AddLayer([Open(0), Open(10)]);
        layers.AddLayer([Open(0), Open(10)]);

        layers.CloseInLastLayer(10);

        Assert.Empty(Columns(layers[0], solid: true));
        Assert.Equal(Enumerable.Range(10, 10), Columns(layers[1], solid: true));
    }

    [Fact]
    public void Clear_NextFrame_KeepsOnlyItsOwnLayers()
    {
        using DoomRenderer renderer = Draw(Room(512));
        var player = PlayerAt(64, 128);

        _ = renderer.DrawFrame(player);

        Assert.Equal(1, renderer.LayerWalls.LayerCount);
        Assert.Equal(Enumerable.Range(0, Width), Columns(renderer.LayerWalls[0], solid: true));
    }
}
