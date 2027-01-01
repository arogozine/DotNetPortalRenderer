using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using static Tests.RenderingEngine.Rendering.TestMaps;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using Loading.Common;
using RenderingEngine;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Textures;
using RenderingEngine.Simulation;
using RenderingEngine.Snapshot;

namespace Tests.RenderingEngine.Rendering;

/// <summary>
/// The strips of a frame, drawn on their own threads, must give the frame that one renderer draws of the whole screen.
/// AI Assisted
/// </summary>
public unsafe class StripRendererTests
{
    private const int Width = 320;
    private const int Height = 200;

    [Theory]
    [InlineData(Width, 1)]
    [InlineData(Width, 2)]
    [InlineData(Width, 3)]
    [InlineData(Width, 8)]
    [InlineData(333, 2)]
    [InlineData(17, 4)]  // narrower than the strips, so some are empty
    public void DrawFrame_EveryFrame_MatchesOneRenderer(int width, int strips)
    {
        MapData map = ParallelRenderTests.CreateHallWithTwoRooms();
        using var whole = CreateDoomRenderer(width, Height, map);
        using StripRenderer split = Create(map, width, strips);

        foreach (float angle in (float[])[0f, 0.6f, 2.5f, 4f])
        {
            FrameSnapshot snapshot = Snapshot(map, angle);
            uint[] expected = Draw(whole, snapshot, width);

            // repeated, so that a race between the strips has a chance to show
            for (int frame = 0; frame < 20; frame++)
            {
                Assert.Equal(expected, Draw(split, snapshot, width));
            }
        }
    }

    [Theory]
    [InlineData(1920, 2)]
    [InlineData(853, 3)]
    [InlineData(640, 8)]
    [InlineData(17, 4)]
    [InlineData(5, 8)]
    public void StripOf_CoversTheScreen_WithEdgesOnCacheLines(int width, int strips)
    {
        ColumnRange[] ranges = [.. Enumerable.Range(0, strips).Select(i => StripRenderer.StripOf(width, strips, i))];

        Assert.Equal(0, ranges[0].From);
        Assert.Equal(width, ranges[^1].To);

        for (int i = 1; i < strips; i++)
        {
            Assert.Equal(ranges[i - 1].To, ranges[i].From);
            Assert.Equal(0, ranges[i].From % 16);
            Assert.True(ranges[i].From <= ranges[i].To);
        }
    }

    [Fact]
    public void Dispose_Twice_AndDrawingAfterIt_Throws()
    {
        MapData map = Room(512);
        StripRenderer renderer = Create(map, Width, strips: 3);
        FrameSnapshot snapshot = Snapshot(map, angle: 0f);
        _ = (nint)renderer.DrawFrame(snapshot);

        renderer.Dispose();
        renderer.Dispose();

        _ = Assert.Throws<ObjectDisposedException>(() => _ = (nint)renderer.DrawFrame(snapshot));
    }

    [Fact]
    public void Dispose_BeforeAnyFrame_DoesNotWaitForThreadsThatNeverStarted()
    {
        using StripRenderer renderer = Create(Room(512), Width, strips: 2);
    }

    private static StripRenderer Create(MapData map, int width, int strips) =>
        new(GameResourceType.Doom, map, new TextureStore(), width, Height, strips);

    private static FrameSnapshot Snapshot(MapData map, float angle)
    {
        (float sin, float cos) = MathF.SinCos(angle);
        var world = new WorldState(map);
        var snapshot = new FrameSnapshot { Eye = new Eye { Sector = 0, X = 64f, Y = 128f, Z = 41f, Sin = sin, Cos = cos, Angle = angle } };
        snapshot.CopyStates(world.Sectors, world.Sprites);

        return snapshot;
    }

    // cleared first, as a pixel that nothing draws would otherwise keep what was in memory
    private static uint[] Draw(IFrameRenderer renderer, FrameSnapshot snapshot, int width)
    {
        new Span<uint>(renderer.Buffer, width * Height).Clear();

        return new ReadOnlySpan<uint>(renderer.DrawFrame(snapshot), width * Height).ToArray();
    }
}
