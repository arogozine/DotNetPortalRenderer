using RenderingEngine.Snapshot;
using SoftwareRendererModels.Geometry;
using SoftwareRendererModels.Map;
using System.Numerics;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Walls;

namespace Tests.RenderingEngine.Rendering.Walls;

// AI Assisted
internal static class WallTestFactory
{
    public const int Width = 640;
    public const int Height = 400;

    public static MapSector CreateSector(int id = 0, params MapWall[] walls) => new(id, stateId: id, walls);

    /// <summary>a wall whose index is its id, so that a new frame buffer stays small</summary>
    public static MapWall CreateIndexedWall(int id, Vector2 pointA, Vector2 pointB, int? sectorTo = null) =>
        CreateWall(id, pointA, pointB, sectorTo, index: id);

    public static Eye CreatePlayer() => RenderTestHelpers.PlayerAt(0f, 0f, 0f);

    public static MapWall CreateWall(int id, Vector2 pointA, Vector2 pointB, int? sectorTo = null, bool mirror = false, int? index = null) => new()
    {
        Id = id,
        Index = index ?? TestSectors.NextWallIndex(),
        PointA = pointA,
        PointB = pointB,
        Neighbor = sectorTo,
        UpperTexture = null,
        MiddleTexture = null,
        LowerTexture = null,
        IsMirror = mirror
    };

    /// <summary>
    /// Camera at the origin looking along +Y, so world and rotated coordinates are identical
    /// </summary>
    public static MapWall Rotate(MapWall wall, WallFrameBuffer walls)
    {
        ref WallFrame frame = ref walls.For(wall);
        frame.R1 = wall.PointA;
        frame.R2 = wall.PointB;
        return wall;
    }

    /// <summary>
    /// the wall as seen by a camera at (<paramref name="px"/>, <paramref name="py"/>)
    /// </summary>
    public static MapWall Rotate(MapWall wall, WallFrameBuffer walls, float sin, float cos, float px, float py)
    {
        ref WallFrame frame = ref walls.For(wall);
        frame.R1 = Geometry2D.RotateVertex(wall.PointA, sin, cos, px, py);
        frame.R2 = Geometry2D.RotateVertex(wall.PointB, sin, cos, px, py);
        return wall;
    }

    public static WallSelector CreateHelper(WallFrameBuffer walls) => new(RenderTestHelpers.ResourcesWithoutBuffers(Width, Height, walls));
}
