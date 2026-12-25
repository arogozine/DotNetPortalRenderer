using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using static Tests.RenderingEngine.Rendering.TestMaps;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using RenderingEngine.Loading;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Textures;

namespace Tests.RenderingEngine.Rendering.Walls;

// AI Assisted
public unsafe class TransparentWallTests
{
    private const int Width = 320;
    private const int Height = 200;

    // the columns the grate shows in, looking along +X
    private static int[] GrateColumns(RenderableSector[] sectors)
    {
        using var renderer = new DoomRenderer(Width, Height, Assets(), new TextureStore()) { Sprites = [], Sectors = sectors };
        var player = new PlayerFrame { Sector = 0, Sin = 0f, Cos = 1f, X = 64, Y = 128, Z = 41f };
        uint[] frame = new ReadOnlySpan<uint>(renderer.DrawFrame(player), Width * Height).ToArray();

        return [.. Enumerable.Range(0, frame.Length)
            .Where(i => new BGRA(frame[i]) is var p && p.R - p.G > 40)
            .Select(i => i % Width)
            .Distinct()
            .Order()];
    }

    [Fact]
    public void DrawTransparentWall_AcrossADoorway_IsDrawn()
    {
        Assert.Contains(Width / 2, GrateColumns(GratedRooms(pillar: false)));
    }

    [Fact]
    public void DrawTransparentWall_BehindAPillar_IsHiddenWhereThePillarIs()
    {
        int[] open = GrateColumns(GratedRooms(pillar: false));
        int[] behind = GrateColumns(GratedRooms(pillar: true));

        Assert.DoesNotContain(Width / 2, behind);
        Assert.NotEmpty(behind);
        Assert.Subset(open.ToHashSet(), behind.ToHashSet());
    }
}
