using static Tests.RenderingEngine.Rendering.Mirrors.MirrorTestFactory;
using SoftwareRendererModels.Map;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Mirrors;

namespace Tests.RenderingEngine.Rendering.Mirrors;

// AI Assisted
public class MirroredSectorTableResetTests
{
    [Fact]
    public void BeginFrame_WhenTheTableIsMostlyFull_DropsTheCopies()
    {
        MirroredSectorTable table = CreateRoomPairTable(capacity: 2);
        MapSector first = table.EnterNeighbor(table.Table[0].Walls[0])!;
        Assert.NotNull(table.Table[3]);

        table.BeginFrame();

        Assert.Null(table.Table[2]);
        Assert.Null(table.Table[3]);
        Assert.NotSame(first, table.EnterNeighbor(table.Table[0].Walls[0]));
    }

    [Fact]
    public void BeginFrame_AfterAReset_RestartsViewIdsAndFrameBookkeeping()
    {
        MirroredSectorTable table = CreateRoomPairTable(capacity: 2);
        _ = table.EnterNeighbor(table.Table[0].Walls[0]);
        MirrorView before = table.FrameViews[0];

        table.BeginFrame();
        Assert.Empty(table.FrameViews);
        MapSector copy = table.EnterNeighbor(table.Table[0].Walls[0])!;

        Assert.Single(table.FrameViews);
        Assert.NotSame(before, table.FrameViews[0]);
        Assert.Equal(before.Id, table.Mirrors[copy.Id]!.ViewId);
    }

    [Fact]
    public void BeginFrame_AfterAReset_CopiesAreUsableAgain()
    {
        // a copy's mirror reserves a slot for the next reflection, so the doorway copy needs a third one
        MirroredSectorTable table = CreateRoomPairTable(capacity: 3);
        _ = table.EnterNeighbor(table.Table[0].Walls[0]);
        table.BeginFrame();

        MapSector copy = table.EnterNeighbor(table.Table[0].Walls[0])!;

        // the doorway of the rebuilt copy leads to the rebuilt copy of the next room
        int neighborSlot = copy.Walls[2].Neighbor!.Value;
        Assert.Same(table.Table[neighborSlot], table.EnterNeighbor(copy.Walls[2]));
        Assert.Equal(1, table.Table[neighborSlot].StateId);
    }

    [Fact]
    public void BeginFrame_BelowThePressureLimit_KeepsTheCopies()
    {
        MirroredSectorTable table = CreateRoomPairTable(capacity: 16);
        MapSector first = table.EnterNeighbor(table.Table[0].Walls[0])!;

        table.BeginFrame();

        Assert.Same(first, table.Table[2]);
    }
}
