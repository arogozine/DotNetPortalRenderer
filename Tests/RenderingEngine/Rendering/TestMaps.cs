using static Tests.RenderingEngine.Rendering.RenderTestHelpers;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Loading;
using RenderingEngine.Loading.Common;

namespace Tests.RenderingEngine.Rendering;

// AI Assisted
internal static class TestMaps
{
    public readonly record struct Corner(float X, float Y, int? Neighbor = null, bool Mirror = false, bool Grate = false);

    // the rules take texture sizes from the store, so a store without the test textures reads past them
    public static AssetStore Assets()
    {
        var assets = new AssetStore();
        assets.Add("solid", Solid(BGRA.White).Build().Texture);

        return assets;
    }

    // walls run clockwise around the sector, and the other way around a pillar
    private static SectorBuilder Sector(int id, Corner[] outline, Corner[]? pillar = null)
    {
        var sector = new SectorBuilder
        {
            Id = id,
            Settings = MapSectorSettings.None,
            Floor = 0,
            Ceiling = 128,
            FloorTexture = Solid(BGRA.Green),
            CeilingTexture = Solid(BGRA.Blue),
            FloorShade = 255,
            CeilingShade = 255
        };

        int wall = id * 100;

        foreach (Corner[] loop in new[] { outline, pillar ?? [] })
        {
            for (int i = 0; i < loop.Length; i++, wall++)
            {
                Corner a = loop[i];
                Corner b = loop[(i + 1) % loop.Length];

                sector.Walls.Add(new LineBuilder
                {
                    Id = wall,
                    PointA = new LineVector(wall * 2, new Vector2(a.X, a.Y)),
                    PointB = new LineVector((wall * 2) + 1, new Vector2(b.X, b.Y)),
                    SectorTo = a.Neighbor,
                    IsMirror = a.Mirror,
                    UpperTexture = null,
                    MiddleTexture = a.Neighbor is null ? Solid(BGRA.White) : a.Grate ? Solid(BGRA.Red) : null,
                    LowerTexture = null,
                    UpperShade = 255,
                    LowerShade = 255
                });
            }
        }

        return sector;
    }

    // the texture pass looks at neighbors, so it takes the whole map
    private static RenderableSector[] Map(params SectorBuilder[] sectors)
    {
        TexturePropertiesPass.DetermineUntiledTextures([.. sectors]);

        return [.. sectors.Select(sector => GameRenderStateLoader.ParseMapSector(sector.Build()))];
    }

    public static RenderableSector[] Room(float depth) =>
        Map(Sector(0, [new(depth, 256), new(depth, 0), new(0, 0), new(0, 256)]));

    // the far wall is a mirror, which leads back into its own sector
    public static RenderableSector[] MirrorRoom() =>
        Map(Sector(0, [new(512, 256, 0, true), new(512, 0), new(0, 0), new(0, 256)]));

    // two rooms side by side, joined by a doorway from y = 64 to y = 192 at x = 256
    public static RenderableSector[] TwoRooms() => Map(
        Sector(0, [new(256, 256), new(256, 192, 1), new(256, 64), new(256, 0), new(0, 0), new(0, 256)]),
        Sector(1, [new(512, 256), new(512, 0), new(256, 0), new(256, 64, 0), new(256, 192), new(256, 256)]));

    // TwoRooms with a see-through texture across the doorway, and optionally a pillar in front of it
    public static RenderableSector[] GratedRooms(bool pillar) => Map(
        Sector(0,
            [new(256, 256), new(256, 192, 1, Grate: true), new(256, 64), new(256, 0), new(0, 0), new(0, 256)],
            pillar ? [new(200, 160), new(200, 96), new(232, 96), new(232, 160)] : null),
        Sector(1, [new(512, 256), new(512, 0), new(256, 0), new(256, 64, 0), new(256, 192), new(256, 256)]));

    public static RenderableSector[] RoomWithPillar() => Map(
        Sector(0,
            [new(512, 256), new(512, 0), new(0, 0), new(0, 256)],
            [new(200, 160), new(200, 96), new(232, 96), new(232, 160)]));

    // the far half of the upper side is cut away
    public static RenderableSector[] CornerRoom() =>
        Map(Sector(0, [new(256, 256), new(256, 128), new(512, 128), new(512, 0), new(0, 0), new(0, 256)]));
}
