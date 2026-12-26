using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using System.Numerics;
using Loading.Common;

namespace Tests.RenderingEngine.Rendering;

// AI Assisted
internal static class TestMaps
{
    public readonly record struct Corner(float X, float Y, int? Neighbor = null, bool Mirror = false, bool Grate = false);

    /// <summary>a lit sector from 0 to 128 without walls. Green floor and blue ceiling unless given.</summary>
    public static SectorBuilder EmptySector(int id = 0, TextureInfoBuilder? floor = null, TextureInfoBuilder? ceiling = null) => new()
    {
        Id = id,
        Settings = MapSectorSettings.None,
        Floor = 0,
        Ceiling = 128,
        FloorTexture = floor ?? Solid(BGRA.Green),
        CeilingTexture = ceiling ?? Solid(BGRA.Blue),
        FloorShade = 255,
        CeilingShade = 255,
        WallShade = 255
    };

    /// <summary>a lit wall, or a portal when <paramref name="sectorTo"/> is given</summary>
    public static LineBuilder Wall(int id, Vector2 a, Vector2 b, TextureInfoBuilder? middle, int? sectorTo = null) => new()
    {
        Id = id,
        PointA = a,
        PointB = b,
        SectorTo = sectorTo,
        UpperTexture = null,
        MiddleTexture = middle,
        LowerTexture = null,
        UpperShade = 255,
        LowerShade = 255
    };

    /// <summary>a sector whose walls lead from each corner to the next. The corners are given clockwise.</summary>
    public static SectorBuilder Polygon(int id, params Vector2[] corners)
    {
        SectorBuilder sector = EmptySector(id);

        for (int i = 0; i < corners.Length; i++)
        {
            sector.Walls.Add(Wall(i, corners[i], corners[(i + 1) % corners.Length], Solid(BGRA.White)));
        }

        return sector;
    }

    // walls run clockwise around the sector, and the other way around a pillar
    private static SectorBuilder Sector(int id, Corner[] outline, Corner[]? pillar = null)
    {
        SectorBuilder sector = EmptySector(id);
        int wall = id * 100;

        foreach (Corner[] loop in new[] { outline, pillar ?? [] })
        {
            for (int i = 0; i < loop.Length; i++, wall++)
            {
                Corner a = loop[i];
                Corner b = loop[(i + 1) % loop.Length];

                TextureInfoBuilder? middle = a.Neighbor is null ? Solid(BGRA.White) : a.Grate ? Solid(BGRA.Red) : null;
                LineBuilder line = Wall(wall, new Vector2(a.X, a.Y), new Vector2(b.X, b.Y), middle, a.Neighbor);
                line.IsMirror = a.Mirror;

                sector.Walls.Add(line);
            }
        }

        return sector;
    }

    // the texture pass looks at neighbors, so it takes the whole map
    public static MapData Map(params SectorBuilder[] sectors)
    {
        TexturePropertiesPass.DetermineUntiledTextures([.. sectors]);

        return new MapData
        {
            Player = new PlayerStartDefinition { Where = default, ViewAngle = 0f, Sector = 0 },
            Sectors = [.. sectors.Select(TestSectors.BuildGeometry)],
            InitialSectors = [.. sectors.Select(static sector => sector.BuildState())],
            InitialSprites = []
        };
    }

    public static MapData WithSprites(this MapData map, params SpriteState[] sprites) => new()
    {
        Player = map.Player,
        Sectors = map.Sectors,
        InitialSectors = map.InitialSectors,
        InitialSprites = sprites
    };

    public static MapData Room(float depth) =>
        Map(Sector(0, [new(depth, 256), new(depth, 0), new(0, 0), new(0, 256)]));

    // the far wall is a mirror, which leads back into its own sector
    public static MapData MirrorRoom() =>
        Map(Sector(0, [new(512, 256, 0, true), new(512, 0), new(0, 0), new(0, 256)]));

    // two rooms side by side, joined by a doorway from y = 64 to y = 192 at x = 256
    public static MapData TwoRooms() => Map(
        Sector(0, [new(256, 256), new(256, 192, 1), new(256, 64), new(256, 0), new(0, 0), new(0, 256)]),
        Sector(1, [new(512, 256), new(512, 0), new(256, 0), new(256, 64, 0), new(256, 192), new(256, 256)]));

    // TwoRooms with a see-through texture across the doorway, and optionally a pillar in front of it
    public static MapData GratedRooms(bool pillar) => Map(
        Sector(0,
            [new(256, 256), new(256, 192, 1, Grate: true), new(256, 64), new(256, 0), new(0, 0), new(0, 256)],
            pillar ? [new(200, 160), new(200, 96), new(232, 96), new(232, 160)] : null),
        Sector(1, [new(512, 256), new(512, 0), new(256, 0), new(256, 64, 0), new(256, 192), new(256, 256)]));

    // TwoRooms with a texture of zero texels across the doorway, either one-way or see-through
    public static MapData DoorwayRooms(bool oneWay)
    {
        SectorBuilder near = Sector(0, [new(256, 256), new(256, 192, 1, Grate: true), new(256, 64), new(256, 0), new(0, 0), new(0, 256)]);
        near.Walls[1].MiddleTexture = Solid(default);
        near.Walls[1].IsOneWay = oneWay;

        return Map(near, Sector(1, [new(512, 256), new(512, 0), new(256, 0), new(256, 64, 0), new(256, 192), new(256, 256)]));
    }

    // TwoRooms with the given texture across the doorway, see-through
    public static MapData MaskedRooms(TextureInfoBuilder middle)
    {
        SectorBuilder near = Sector(0, [new(256, 256), new(256, 192, 1, Grate: true), new(256, 64), new(256, 0), new(0, 0), new(0, 256)]);
        near.Walls[1].MiddleTexture = middle;

        return Map(near, Sector(1, [new(512, 256), new(512, 0), new(256, 0), new(256, 64, 0), new(256, 192), new(256, 256)]));
    }

    // a one-way doorway into a room with a higher floor and a lower ceiling, so there are steps above and below it
    public static MapData SteppedOneWayRooms(BGRA upper, BGRA middle, BGRA lower)
    {
        SectorBuilder near = Sector(0, [new(256, 256), new(256, 192, 1), new(256, 64), new(256, 0), new(0, 0), new(0, 256)]);
        near.Walls[1].UpperTexture = Solid(upper);
        near.Walls[1].MiddleTexture = Solid(middle);
        near.Walls[1].LowerTexture = Solid(lower);
        near.Walls[1].IsOneWay = true;

        SectorBuilder far = Sector(1, [new(512, 256), new(512, 0), new(256, 0), new(256, 64, 0), new(256, 192), new(256, 256)]);
        far.Floor = 32;
        far.Ceiling = 96;
        far.Walls[3].UpperTexture = Solid(upper);
        far.Walls[3].LowerTexture = Solid(lower);

        return Map(near, far);
    }

    public static MapData RoomWithPillar() => Map(
        Sector(0,
            [new(512, 256), new(512, 0), new(0, 0), new(0, 256)],
            [new(200, 160), new(200, 96), new(232, 96), new(232, 160)]));

    // the far half of the upper side is cut away
    public static MapData CornerRoom() =>
        Map(Sector(0, [new(256, 256), new(256, 128), new(512, 128), new(512, 0), new(0, 0), new(0, 256)]));
}
