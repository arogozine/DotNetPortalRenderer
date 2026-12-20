using SoftwareRendererModels.FixedState;
using System.Numerics;

namespace Tests.RenderingEngine.Rendering.Mirrors;

// AI Assisted
internal static class MirrorTestFactory
{
    public static LineDefinition CreateLine(int id, Vector2 a, Vector2 b, int? sectorTo = null, bool mirror = false) => new()
    {
        Id = id,
        PointA = new LineVector(id * 2, a),
        PointB = new LineVector((id * 2) + 1, b),
        SectorTo = sectorTo,
        UpperTexture = null,
        MiddleTexture = null,
        LowerTexture = null,
        UpperShade = 0,
        LowerShade = 0,
        IsMirror = mirror
    };

    public static SectorDefinition CreateMapSector(int id, MapSectorSettings settings, float? floorSlope, params LineDefinition[] lines)
    {
        var sector = new SectorDefinition
        {
            Id = id,
            Settings = settings,
            Floor = 0,
            Ceiling = 128,
            FloorTexture = null!,
            CeilingTexture = null!,
            FloorShade = 0,
            CeilingShade = 0,
            FloorSlope = floorSlope
        };

        sector.Walls.AddRange(lines);
        return sector;
    }

    public static SectorDefinition CreateMapSector(int id, params LineDefinition[] lines) =>
        CreateMapSector(id, MapSectorSettings.None, null, lines);

    /// <summary>
    /// A room whose first wall (x = 10) is a mirror that looks back into the room, with a doorway into a second room at x = 0
    /// </summary>
    public static (SectorDefinition Room, SectorDefinition Next) CreateRoomPair(MapSectorSettings settings = MapSectorSettings.None, float? floorSlope = null)
    {
        SectorDefinition room = CreateMapSector(0, settings, floorSlope,
            CreateLine(0, new Vector2(10, 0), new Vector2(10, 5), sectorTo: 0, mirror: true),
            CreateLine(1, new Vector2(10, 5), new Vector2(0, 5)),
            CreateLine(2, new Vector2(0, 5), new Vector2(0, 0), sectorTo: 1),
            CreateLine(3, new Vector2(0, 0), new Vector2(10, 0)));

        SectorDefinition next = CreateMapSector(1,
            CreateLine(4, new Vector2(0, 5), new Vector2(-5, 5)),
            CreateLine(5, new Vector2(-5, 5), new Vector2(-5, 0)),
            CreateLine(6, new Vector2(-5, 0), new Vector2(0, 0)),
            CreateLine(7, new Vector2(0, 0), new Vector2(0, 5), sectorTo: 0));

        return (room, next);
    }
}
