using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using Tooling;
using RenderingEngine.Geometry;

namespace RenderingEngine.Simulation;

// AI Assisted
// the ways of finding which sector a point is in
internal static class SectorLocator
{
    [ThreadStatic]
    private static HashSet<int>? _checkedSectors;

    [ThreadStatic]
    private static Queue<int>? _uncheckedSectors;

    /// <summary>
    /// The first sector, in map order, that contains <paramref name="point"/>
    /// </summary>
    public static int? FindFirst(ReadOnlySpan<SectorDefinition> sectors, Vector2 point)
    {
        for (int i = 0; i < sectors.Length; i++)
        {
            if (Geometry2D.IsPointInPolygon(CollectionsMarshal.AsSpan(sectors[i].Walls), point))
            {
                return i;
            }
        }

        return null;
    }

    /// <summary>
    /// The nearest sector containing <paramref name="point"/> that can be reached from <paramref name="startSector"/> through portals
    /// </summary>
    public static int? FindConnected(ReadOnlySpan<RenderableSector> sectors, int startSector, Vector2 point)
    {
        HashSet<int> checkedSectors = _checkedSectors ??= [];
        Queue<int> uncheckedSectors = _uncheckedSectors ??= new();

        checkedSectors.Clear();
        uncheckedSectors.Clear();
        uncheckedSectors.Enqueue(startSector);

        while (uncheckedSectors.TryDequeue(out int i))
        {
            RenderableSector sector = sectors[i];

            if (Geometry2D.IsPointInPolygon(sector.Walls, point))
            {
                return i;
            }

            foreach (RenderableWall wall in sector.Walls)
            {
                if (wall.IsPortal && checkedSectors.Add(wall.Neighbor!.Value))
                {
                    uncheckedSectors.Enqueue(wall.Neighbor.Value);
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Of all the sectors containing <paramref name="point"/>, the one <see cref="SectorInSectorComparer"/> orders first
    /// </summary>
    public static int? FindInnermost(ReadOnlySpan<RenderableSector> sectors, Vector2 point)
    {
        List<RenderableSector> candidates = [];

        for (int i = sectors.Length - 1; i >= 0; i--)
        {
            if (Geometry2D.IsPointInPolygon(sectors[i].Walls, point))
            {
                candidates.Add(sectors[i]);
            }
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        ArraySortHelper.Sort(CollectionsMarshal.AsSpan(candidates), SectorInSectorComparer.Default);

        return candidates[0].Id;
    }
}
