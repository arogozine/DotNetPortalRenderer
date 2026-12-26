using SoftwareRendererModels.Map;
using System.Numerics;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Mirrors;

namespace Tests.RenderingEngine.Rendering.Mirrors;

// AI Assisted
internal static class MirrorTestFactory
{
    public static MapWall CreateLine(int id, Vector2 a, Vector2 b, int? sectorTo = null, bool mirror = false, bool oneWay = false) => new()
    {
        Id = id,
        Index = TestSectors.NextWallIndex(),
        PointA = a,
        PointB = b,
        Neighbor = sectorTo,
        UpperTexture = null,
        MiddleTexture = null,
        LowerTexture = null,
        IsMirror = mirror,
        IsOneWay = oneWay
    };

    public static MapSector CreateMapSector(int id, params MapWall[] walls) => new(id, stateId: id, walls);

    /// <summary>
    /// A room whose first wall (x = 10) is a mirror that looks back into the room, with a doorway into a second room at x = 0
    /// </summary>
    public static (MapSector Room, MapSector Next) CreateRoomPair()
    {
        MapSector room = CreateMapSector(0,
            CreateLine(0, new Vector2(10, 0), new Vector2(10, 5), sectorTo: 0, mirror: true),
            CreateLine(1, new Vector2(10, 5), new Vector2(0, 5)),
            CreateLine(2, new Vector2(0, 5), new Vector2(0, 0), sectorTo: 1),
            CreateLine(3, new Vector2(0, 0), new Vector2(10, 0)));

        MapSector next = CreateMapSector(1,
            CreateLine(4, new Vector2(0, 5), new Vector2(-5, 5)),
            CreateLine(5, new Vector2(-5, 5), new Vector2(-5, 0)),
            CreateLine(6, new Vector2(-5, 0), new Vector2(0, 0)),
            CreateLine(7, new Vector2(0, 0), new Vector2(0, 5), sectorTo: 0));

        return (room, next);
    }

    public static MirroredSectorTable CreateRoomPairTable(WallFrameBuffer? walls = null, int capacity = 16)
    {
        (MapSector room, MapSector next) = CreateRoomPair();

        return new MirroredSectorTable([room, next], walls ?? new WallFrameBuffer(), capacity);
    }

    public static void AssertClose(Vector2 expected, Vector2 actual)
    {
        Assert.Equal(expected.X, actual.X, 0.001f);
        Assert.Equal(expected.Y, actual.Y, 0.001f);
    }
}
