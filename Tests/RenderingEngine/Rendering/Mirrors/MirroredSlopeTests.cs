using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Geometry;
using RenderingEngine.Loading;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Mirrors;
using Tests.RenderingEngine.Rendering.Walls;

namespace Tests.RenderingEngine.Rendering.Mirrors;

// AI Assisted
public class MirroredSlopeTests
{
    private const float Slope = 0.5f;

    private static MirroredSectorTable CreateTable(MapSectorSettings settings, float? floorSlope, WallFrameBuffer? walls = null)
    {
        (SectorDefinition room, SectorDefinition next) = MirrorTestFactory.CreateRoomPair(settings, floorSlope);

        return new MirroredSectorTable(
            [GameRenderStateLoader.ParseMapSector(room), GameRenderStateLoader.ParseMapSector(next)],
            walls ?? new WallFrameBuffer(), capacity: 16);
    }

    private static float FloorAt(RenderableSector sector, Vector2 point) =>
        SlopeMath.CalculateZAtPoint(sector, point, sector.Walls[0].PointA, sector.Walls[0].PointB).FloorZ;

    [Fact]
    public void CalculateZAtPoint_MirroredCopy_HasTheSameHeightAtTheReflectedPoint()
    {
        MirroredSectorTable table = CreateTable(MapSectorSettings.SlopeFloor, Slope);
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
        var context = new RenderContext();
        MirroredSectorTable table = CreateTable(MapSectorSettings.None, null, context.WallFrames);
        RenderableSector[] sectors = table.Table[..2]!;
        RenderableSector sector = sectors[0];
        RenderableSector sloped = GameRenderStateLoader.ParseMapSector(
            MirrorTestFactory.CreateMapSector(1, MapSectorSettings.SlopeFloor, Slope,
                MirrorTestFactory.CreateLine(4, new Vector2(0, 5), new Vector2(-5, 5)),
                MirrorTestFactory.CreateLine(5, new Vector2(-5, 5), new Vector2(-5, 0)),
                MirrorTestFactory.CreateLine(6, new Vector2(-5, 0), new Vector2(0, 0)),
                MirrorTestFactory.CreateLine(7, new Vector2(0, 0), new Vector2(0, 5), sectorTo: 0)));
        sectors[1] = sloped;
        PlayerFrame player = new() { Sin = 0.6f, Cos = 0.8f, X = 1f, Y = 2f, Z = 0f };

        WallTestFactory.CreateHelper(context).CalculateNeighborSlopeReferences(player, sectors, sector);

        WallFrame doorway = context.WallFrames.For(sector.Walls[2]);
        Assert.Equal(Geometry2D.RotateVertex(sloped.Walls[0].PointA, player.Sin, player.Cos, player.X, player.Y), doorway.NeighborSlopeRef1);
        Assert.Equal(Geometry2D.RotateVertex(sloped.Walls[0].PointB, player.Sin, player.Cos, player.X, player.Y), doorway.NeighborSlopeRef2);
    }

    [Fact]
    public void CalculateNeighborSlopeReferences_FlatSectors_LeavesTheReferencesUntouched()
    {
        var context = new RenderContext();
        MirroredSectorTable table = CreateTable(MapSectorSettings.None, null, context.WallFrames);
        RenderableSector[] sectors = table.Table[..2]!;

        WallTestFactory.CreateHelper(context).CalculateNeighborSlopeReferences(WallTestFactory.CreatePlayer(), sectors, sectors[0]);

        Assert.Equal(Vector2.Zero, context.WallFrames.For(sectors[0].Walls[2]).NeighborSlopeRef1);
        Assert.Equal(Vector2.Zero, context.WallFrames.For(sectors[0].Walls[2]).NeighborSlopeRef2);
    }
}
