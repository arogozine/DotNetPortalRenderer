using SoftwareRendererModels;
using System.Numerics;

namespace Tests.RenderingEngine.Engine
{
    // AI Assisted
    internal static class MirrorTestFactory
    {
        public static Line CreateLine(int id, Vector2 a, Vector2 b, int? sectorTo = null, bool mirror = false) => new()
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

        public static MapSector CreateMapSector(int id, MapSectorSettings settings, float? floorSlope, params Line[] lines)
        {
            var sector = new MapSector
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

        public static MapSector CreateMapSector(int id, params Line[] lines) =>
            CreateMapSector(id, MapSectorSettings.None, null, lines);

        /// <summary>
        /// A room whose first wall (x = 10) is a mirror that looks back into the room, with a doorway into a second room at x = 0
        /// </summary>
        public static (MapSector Room, MapSector Next) CreateRoomPair(MapSectorSettings settings = MapSectorSettings.None, float? floorSlope = null)
        {
            MapSector room = CreateMapSector(0, settings, floorSlope,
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
    }
}
