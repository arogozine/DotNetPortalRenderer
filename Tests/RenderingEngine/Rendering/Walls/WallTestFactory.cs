using RenderingEngine.Snapshot;
using SoftwareRendererModels.Geometry;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Walls;

namespace Tests.RenderingEngine.Rendering.Walls;

// AI Assisted
internal static class WallTestFactory
{
    public const int Width = 640;
    public const int Height = 400;

    public static RenderableSector CreateSector(int id = 0, int floor = 0, int ceiling = 128, int wallCount = 0, int mirrorViewId = 0)
    {
        var mapSector = new SectorDefinition
        {
            Id = id,
            Settings = MapSectorSettings.None,
            Floor = floor,
            Ceiling = ceiling,
            FloorTexture = null!,
            CeilingTexture = null!,
            FloorShade = 0,
            CeilingShade = 0,
            Mirror = mirrorViewId == 0 ? null : new MirrorInfo { SourceSectorId = id, ViewId = mirrorViewId, InverseTransform = Matrix3x2.Identity }
        };

        return new RenderableSector { Definition = mapSector, Walls = new RenderableWall[wallCount] };
    }

    public static RenderableWall AddWall(RenderableSector sector, int index, Vector2 pointA, Vector2 pointB, int? sectorTo = null)
    {
        RenderableWall wall = CreateWall(sector, index, pointA, pointB, sectorTo, index: index);
        sector.Walls[index] = wall;
        return wall;
    }

    public static Eye CreatePlayer() => RenderTestHelpers.PlayerAt(0f, 0f, 0f);

    public static RenderableWall CreateWall(RenderableSector sector, int id, Vector2 pointA, Vector2 pointB, int? sectorTo = null, bool mirror = false, int? index = null)
    {
        var line = new LineDefinition
        {
            Id = id,
            PointA = new LineVector(id * 2, pointA),
            PointB = new LineVector((id * 2) + 1, pointB),
            SectorTo = sectorTo,
            UpperTexture = null,
            MiddleTexture = null,
            LowerTexture = null,
            UpperShade = 0,
            LowerShade = 0,
            IsMirror = mirror
        };

        return new RenderableWall { Line = line, Sector = sector, Index = index ?? TestSectors.NextWallIndex() };
    }

    /// <summary>
    /// Camera at the origin looking along +Y, so world and rotated coordinates are identical
    /// </summary>
    public static RenderableWall Rotate(RenderableWall wall, WallFrameBuffer walls)
    {
        ref WallFrame frame = ref walls.For(wall);
        frame.R1 = wall.PointA;
        frame.R2 = wall.PointB;
        return wall;
    }

    /// <summary>
    /// the wall as seen by a camera at (<paramref name="px"/>, <paramref name="py"/>)
    /// </summary>
    public static RenderableWall Rotate(RenderableWall wall, WallFrameBuffer walls, float sin, float cos, float px, float py)
    {
        ref WallFrame frame = ref walls.For(wall);
        frame.R1 = Geometry2D.RotateVertex(wall.PointA, sin, cos, px, py);
        frame.R2 = Geometry2D.RotateVertex(wall.PointB, sin, cos, px, py);
        return wall;
    }

    public static WallSelector CreateHelper(WallFrameBuffer walls) => new(RenderTestHelpers.ResourcesWithoutBuffers(Width, Height, walls));
}
