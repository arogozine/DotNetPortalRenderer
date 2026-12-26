using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using static Tests.RenderingEngine.Rendering.TestMaps;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Loading.Common;

namespace Tests.RenderingEngine.Rendering;

// AI Assisted
// the eye may stand exactly on a wall or on a portal, where the depth of that wall is zero
public unsafe class EyeOnWallRenderTests
{
    private const int Width = 320;
    private const int Height = 200;
    private const float Size = 256f;
    private const int Angles = 16;

    private static LineBuilder Line(int id, Vector2 a, Vector2 b, int? sectorTo = null) =>
        Wall(id, a, b, sectorTo is null ? Solid(BGRA.White) : null, sectorTo);

    private static SectorBuilder Room(int id, params LineBuilder[] lines)
    {
        SectorBuilder sector = EmptySector(id);

        sector.Walls.AddRange(lines);
        return sector;
    }

    // two square rooms side by side, joined at x = Size. Walls run clockwise.
    private static RenderableSector[] CreateRooms()
    {
        SectorBuilder west = Room(0,
            Line(0, new Vector2(Size, Size), new Vector2(Size, 0), sectorTo: 1),
            Line(1, new Vector2(Size, 0), new Vector2(0, 0)),
            Line(2, new Vector2(0, 0), new Vector2(0, Size)),
            Line(3, new Vector2(0, Size), new Vector2(Size, Size)));

        SectorBuilder east = Room(1,
            Line(4, new Vector2(Size, 0), new Vector2(Size, Size), sectorTo: 0),
            Line(5, new Vector2(Size, Size), new Vector2(Size * 2, Size)),
            Line(6, new Vector2(Size * 2, Size), new Vector2(Size * 2, 0)),
            Line(7, new Vector2(Size * 2, 0), new Vector2(Size, 0)));

        return Map(west, east);
    }

    [Theory]
    [InlineData(Size / 2, 0f)] // on a solid wall
    [InlineData(0f, 0f)] // in a corner
    [InlineData(Size, Size / 2)] // on a portal
    [InlineData(Size, 0f)] // on the end of a portal
    [InlineData(Size / 2, Size / 2)] // control
    public void Render_EyeOnAWall_FillsEveryPixel(float x, float y)
    {
        RenderableSector[] sectors = CreateRooms();

        using var renderer = CreateDoomRenderer(Width, Height, sectors);

        for (int step = 0; step < Angles; step++)
        {
            (float sin, float cos) = MathF.SinCos(MathF.Tau * step / Angles);
            var player = PlayerAt(x, y, sin: sin, cos: cos);
            Span<uint> buffer = new(renderer.Buffer, Width * Height);
            buffer.Clear();

            _ = renderer.DrawFrame(player);

            Assert.False(buffer.Contains(0u), $"angle {step} leaves pixels undrawn");
            Assert.Equal((x, y), (player.X, player.Y));
        }
    }
}
