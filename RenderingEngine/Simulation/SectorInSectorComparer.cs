using SoftwareRendererModels.RenderState;
using RenderingEngine.Geometry;

namespace RenderingEngine.Simulation;

internal sealed class SectorInSectorComparer : IComparer<RenderableSector>
{
    public static readonly SectorInSectorComparer Default = new();

    public int Compare(RenderableSector? x, RenderableSector? y)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);

        if (IsSectorInSector(x, y))
        {
            return -1;
        }

        if (IsSectorInSector(y, x))
        {
            return 1;
        }

        return 0;
    }

    // AI Assisted
    public static bool IsSectorInSector(RenderableSector a, RenderableSector b)
    {
        for (int i = 0; i < a.Walls.Length; i++)
        {
            RenderableWall wall = a.Walls[i];

            if (!Geometry2D.IsPointInPolygon(b.Walls, wall.PointA))
            {
                return false;
            }

            if (!Geometry2D.IsPointInPolygon(b.Walls, wall.PointB))
            {
                return false;
            }
        }

        return true;
    }
}
