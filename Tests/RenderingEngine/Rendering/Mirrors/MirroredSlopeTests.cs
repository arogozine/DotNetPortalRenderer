using RenderingEngine.Snapshot;
using static Tests.RenderingEngine.Rendering.Mirrors.MirrorTestFactory;
using SoftwareRendererModels.Geometry;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Geometry;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Mirrors;
using RenderingEngine.Rendering.Walls;
using Tests.RenderingEngine.Rendering.Walls;

namespace Tests.RenderingEngine.Rendering.Mirrors;

// AI Assisted
public class MirroredSlopeTests
{
    private const float Slope = 0.5f;

    private static float FloorAt(RenderableSector sector, Vector2 point) =>
        SlopeMath.CalculateZAtPoint(sector, point, sector.Walls[0].PointA, sector.Walls[0].PointB).FloorZ;

    [Fact]
    public void CalculateZAtPoint_MirroredCopy_HasTheSameHeightAtTheReflectedPoint()
    {
        MirroredSectorTable table = CreateRoomPairTable(MapSectorSettings.SlopeFloor, Slope);
        RenderableSector room = table.Table[0];
        RenderableSector copy = table.EnterNeighbor(room.Walls[0])!;
        Matrix3x2 transform = table.FrameViews[0].Transform;

        foreach (Vector2 point in new[] { new Vector2(3, 2), new Vector2(9, 4), new Vector2(0.5f, 0.25f) })
        {
            float real = FloorAt(room, point);
            float mirrored = FloorAt(copy, Vector2.Transform(point, transform));

            Assert.Equal(real, mirrored, 0.01f);
        }

        // the floor really slopes: it changes with the distance from the first wall
        Assert.NotEqual(FloorAt(room, new Vector2(3, 2)), FloorAt(room, new Vector2(8, 2)));
    }

    [Fact]
    public void CalculateNeighborSlopeReferences_SlopedNeighbor_StoresItsFirstWallInTheRenderedSpace()
    {
        var wallFrames = new WallFrameBuffer();
        MirroredSectorTable table = CreateRoomPairTable(MapSectorSettings.None, null, wallFrames);
        RenderableSector[] sectors = table.Table[..2]!;
        RenderableSector sector = sectors[0];
        RenderableSector sloped = TestSectors.Parse(
            MirrorTestFactory.CreateMapSector(1, MapSectorSettings.SlopeFloor, Slope,
                MirrorTestFactory.CreateLine(4, new Vector2(0, 5), new Vector2(-5, 5)),
                MirrorTestFactory.CreateLine(5, new Vector2(-5, 5), new Vector2(-5, 0)),
                MirrorTestFactory.CreateLine(6, new Vector2(-5, 0), new Vector2(0, 0)),
                MirrorTestFactory.CreateLine(7, new Vector2(0, 0), new Vector2(0, 5), sectorTo: 0)));
        sectors[1] = sloped;
        Eye player = new() { Sin = 0.6f, Cos = 0.8f, X = 1f, Y = 2f, Z = 0f };

        WallTestFactory.CreateHelper(wallFrames).CalculateNeighborSlopeReferences(RenderTestHelpers.FrameOf(player, sectors), sector);

        WallFrame doorway = wallFrames.For(sector.Walls[2]);
        Assert.Equal(Geometry2D.RotateVertex(sloped.Walls[0].PointA, player.Sin, player.Cos, player.X, player.Y), doorway.NeighborSlopeRef1);
        Assert.Equal(Geometry2D.RotateVertex(sloped.Walls[0].PointB, player.Sin, player.Cos, player.X, player.Y), doorway.NeighborSlopeRef2);
    }

    [Fact]
    public void CalculateNeighborSlopeReferences_FlatSectors_LeavesTheReferencesUntouched()
    {
        var wallFrames = new WallFrameBuffer();
        MirroredSectorTable table = CreateRoomPairTable(MapSectorSettings.None, null, wallFrames);
        RenderableSector[] sectors = table.Table[..2]!;

        WallTestFactory.CreateHelper(wallFrames).CalculateNeighborSlopeReferences(RenderTestHelpers.FrameOf(WallTestFactory.CreatePlayer(), sectors), sectors[0]);

        Assert.Equal(Vector2.Zero, wallFrames.For(sectors[0].Walls[2]).NeighborSlopeRef1);
        Assert.Equal(Vector2.Zero, wallFrames.For(sectors[0].Walls[2]).NeighborSlopeRef2);
    }
}
