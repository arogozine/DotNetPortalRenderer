using Tooling;
using SoftwareRendererModels;
using System.Numerics;

namespace RenderingEngine.Engine;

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

    public static bool IsSectorInSector(RenderableSector a, RenderableSector b)
    {
        for (int i = 0; i < a.Walls.Length; i++)
        {
            RenderableWall wall = a.Walls[i];

            if (!SharedHelpers.IsPointInPolygon(b.Walls, wall.R1))
            {
                return false;
            }

            if (!SharedHelpers.IsPointInPolygon(b.Walls, wall.R2))
            {
                return false;
            }
        }

        return true;
    }
}
