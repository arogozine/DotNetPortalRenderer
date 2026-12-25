using static Tests.RenderingEngine.Rendering.TestMaps;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using RenderingEngine.Loading;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Textures;
using RenderingEngine.Rendering.Walls;

namespace Tests.RenderingEngine.Rendering.Walls;

// AI Assisted
public unsafe class LayerWallsTests
{
    private const int Width = 320;
    private const int Height = 200;

    private static DoomRenderer Draw(RenderableSector[] sectors)
    {
        var renderer = new DoomRenderer(Width, Height, new AssetStore(), new TextureStore()) { Sprites = [], Sectors = sectors };
        var player = new PlayerFrame { Sector = 0, Sin = 0f, Cos = 1f, X = 64, Y = 128, Z = 41f };

        _ = renderer.DrawFrame(player);

        return renderer;
    }

    private static List<int> Columns(ReadOnlySpan<LayerWall> walls, bool? solid = null)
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

    [Fact]
    public void CloseInLastLayer_ClosesOnlyTheWallStartingThereInTheLastLayer()
    {
        static LayerWall Open(int left) => LayerWall.FromLine(left, left + 9, new(-1, 5), new(1, 5), false, 0);

        LayerWalls layers = new();
        layers.AddLayer([Open(0)], [Open(10)]);
        layers.AddLayer([Open(0)], [Open(10)]);

        layers.CloseInLastLayer(10);

        Assert.Empty(Columns(layers[0], solid: true));
        Assert.Equal(Enumerable.Range(10, 10), Columns(layers[1], solid: true));
    }

    [Fact]
    public void Clear_NextFrame_KeepsOnlyItsOwnLayers()
    {
        using DoomRenderer renderer = Draw(Room(512));
        var player = new PlayerFrame { Sector = 0, Sin = 0f, Cos = 1f, X = 64, Y = 128, Z = 41f };

        _ = renderer.DrawFrame(player);

        Assert.Equal(1, renderer.LayerWalls.LayerCount);
        Assert.Equal(Enumerable.Range(0, Width), Columns(renderer.LayerWalls[0], solid: true));
    }
}
