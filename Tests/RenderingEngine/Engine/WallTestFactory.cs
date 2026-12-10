using RenderingEngine.Engine;
using SoftwareRendererModels;
using System.Numerics;

namespace Tests.RenderingEngine.Engine
{
    // AI Assisted
    internal static class WallTestFactory
    {
        public const int Width = 640;
        public const int Height = 400;

        public static RenderableSector CreateSector(int id = 0, int floor = 0, int ceiling = 128, int wallCount = 0, int mirrorViewId = 0)
        {
            var mapSector = new MapSector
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

            return new RenderableSector { MapSector = mapSector, Walls = new RenderableWall[wallCount] };
        }

        public static RenderableWall AddWall(RenderableSector sector, int index, Vector2 pointA, Vector2 pointB, int? sectorTo = null)
        {
            RenderableWall wall = CreateWall(sector, index, pointA, pointB, sectorTo);
            sector.Walls[index] = wall;
            return wall;
        }

        public static PortalPlayerSnapshot CreatePlayer() => new() { Sin = 0f, Cos = 1f, X = 0f, Y = 0f, Z = 0f };

        public static RenderableWall CreateWall(RenderableSector sector, int id, Vector2 pointA, Vector2 pointB, int? sectorTo = null, bool mirror = false)
        {
            var line = new Line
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

            return new RenderableWall { Line = line, Sector = sector };
        }

        /// <summary>
        /// Camera at the origin looking along +Y, so world and rotated coordinates are identical
        /// </summary>
        public static RenderableWall Rotate(RenderableWall wall)
        {
            wall.R1 = wall.PointA;
            wall.R2 = wall.PointB;
            return wall;
        }

        public static WallHelper CreateHelper() => new(Width, Height);
    }
}
