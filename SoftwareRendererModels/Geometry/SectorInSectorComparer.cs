using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;

namespace SoftwareRendererModels.Geometry;

// AI Assisted
internal sealed class SectorInSectorComparer : IComparer<SectorDefinition>
{
    public static readonly SectorInSectorComparer Default = new();

    public int Compare(SectorDefinition? x, SectorDefinition? y)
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

    public static bool IsSectorInSector(SectorDefinition a, SectorDefinition b)
    {
        ReadOnlySpan<LineDefinition> outer = CollectionsMarshal.AsSpan(b.Walls);

        foreach (LineDefinition wall in a.Walls)
        {
            if (!Geometry2D.IsPointInPolygon(outer, wall.PointA))
            {
                return false;
            }

            if (!Geometry2D.IsPointInPolygon(outer, wall.PointB))
            {
                return false;
            }
        }

        return true;
    }
}
