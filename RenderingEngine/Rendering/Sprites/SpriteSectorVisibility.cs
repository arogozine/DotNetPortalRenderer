using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using SoftwareRendererModels.Geometry;
using System.Numerics;

namespace RenderingEngine.Rendering.Sprites;

/// <summary>
/// Tests whether a sprite reaches into a rendered sector. A sprite can be wider than the sector it stands in,
/// so the sectors are followed through the portals the sprite reaches. Nothing is cached between calls,
/// as sprites and walls may move.
/// AI Assisted.
/// </summary>
internal sealed class SpriteSectorVisibility
{
    private const int MaxFootprintPoints = 4;

    public readonly record struct Bounds(Vector2 Min, Vector2 Max);

    private readonly HashSet<int> _visited = [];
    private readonly Stack<int> _pending = new();

    /// <summary>
    /// whether the sprite reaches a rendered sector. Its frame must be up to date, and <see cref="MayReach"/> true.
    /// </summary>
    /// <param name="sectors">the sectors of the map</param>
    /// <param name="renderedSectors">ids of the sectors that were drawn</param>
    /// <param name="billboardAxis">the direction in the map along which the face sprites are spread</param>
    public bool IsVisible(
        in SpriteState sprite,
        in SpriteFrame frame,
        ReadOnlySpan<MapSector> sectors,
        IReadOnlySet<int> renderedSectors,
        Vector2 billboardAxis)
    {
        int origin = sprite.SectorId;

        if (renderedSectors.Contains(origin))
        {
            return true;
        }

        if (origin < 0 || renderedSectors.Count == 0)
        {
            return false;
        }

        Span<Vector2> footprint = stackalloc Vector2[MaxFootprintPoints];
        (float width, _) = frame.Texture.GetScaledDimensions();
        footprint = footprint[..Footprint(in sprite, width, billboardAxis, footprint)];

        _visited.Clear();
        _pending.Clear();
        _ = _visited.Add(origin);
        _pending.Push(origin);

        while (_pending.TryPop(out int sectorId))
        {
            foreach (MapWall wall in sectors[sectorId].Walls)
            {
                // a mirror shows a copy of a sector, it does not lead anywhere
                if (!wall.IsPortal || wall.IsMirror)
                {
                    continue;
                }

                int neighbor = wall.Neighbor!.Value;

                if (_visited.Contains(neighbor) || !Reaches(in sprite, footprint, wall))
                {
                    continue;
                }

                if (renderedSectors.Contains(neighbor))
                {
                    return true;
                }

                _ = _visited.Add(neighbor);
                _pending.Push(neighbor);
            }
        }

        return false;
    }

    /// <summary>the box around the rendered sectors. A sprite outside it cannot reach any of them.</summary>
    public static Bounds BoundsOf(ReadOnlySpan<MapSector> sectors, IReadOnlySet<int> renderedSectors)
    {
        Vector2 min = new(float.MaxValue);
        Vector2 max = new(float.MinValue);

        // HashSet's own enumerator does not allocate
        if (renderedSectors is HashSet<int> set)
        {
            foreach (int sectorId in set)
            {
                Include(sectors[sectorId], ref min, ref max);
            }
        }
        else
        {
            foreach (int sectorId in renderedSectors)
            {
                Include(sectors[sectorId], ref min, ref max);
            }
        }

        // room for the tolerance of the intersection tests
        return new Bounds(min - Vector2.One, max + Vector2.One);

        static void Include(MapSector sector, ref Vector2 min, ref Vector2 max)
        {
            foreach (MapWall wall in sector.Walls)
            {
                min = Vector2.Min(min, Vector2.Min(wall.PointA, wall.PointB));
                max = Vector2.Max(max, Vector2.Max(wall.PointA, wall.PointB));
            }
        }
    }

    /// <summary>
    /// a cheap test to run before <see cref="IsVisible"/>. It only needs the map, not the sprite's frame.
    /// False means the sprite is not visible.
    /// </summary>
    /// <param name="widestView">the width of the widest tile the sprite can show</param>
    public static bool MayReach(in SpriteState sprite, float widestView, in Bounds bounds, IReadOnlySet<int> renderedSectors,
        Vector2 billboardAxis)
    {
        if (renderedSectors.Contains(sprite.SectorId))
        {
            return true;
        }

        Span<Vector2> footprint = stackalloc Vector2[MaxFootprintPoints];
        int count = Footprint(in sprite, widestView, billboardAxis, footprint);

        Vector2 min = footprint[0];
        Vector2 max = footprint[0];

        for (int i = 1; i < count; i++)
        {
            min = Vector2.Min(min, footprint[i]);
            max = Vector2.Max(max, footprint[i]);
        }

        return min.X <= bounds.Max.X && max.X >= bounds.Min.X && min.Y <= bounds.Max.Y && max.Y >= bounds.Min.Y;
    }

    // where the sprite is in the map. Returns the number of points.
    private static int Footprint(in SpriteState sprite, float width, Vector2 billboardAxis, Span<Vector2> footprint)
    {
        if (sprite.Sprite is MapFloorSprite floorSprite)
        {
            Vector2 offset = sprite.Offset;

            footprint[0] = floorSprite.PointA + offset;
            footprint[1] = floorSprite.PointB + offset;
            footprint[2] = floorSprite.PointD + offset;
            footprint[3] = floorSprite.PointC + offset;
            return 4;
        }

        if (sprite.Sprite is MapWallSprite)
        {
            footprint[0] = sprite.PointA;
            footprint[1] = sprite.PointB;
        }
        else
        {
            Vector2 halfWidth = billboardAxis * (width * 0.5f);

            footprint[0] = sprite.Location - halfWidth;
            footprint[1] = sprite.Location + halfWidth;
        }

        return 2;
    }

    private static bool Reaches(in SpriteState sprite, ReadOnlySpan<Vector2> footprint, MapWall wall)
    {
        // two points make one side, more make a closed outline
        int sides = footprint.Length == 2 ? 1 : footprint.Length;

        for (int i = 0; i < sides; i++)
        {
            if (Geometry2D.DoSegmentsIntersect(footprint[i], footprint[(i + 1) % footprint.Length], wall.PointA, wall.PointB))
            {
                return true;
            }
        }

        // a wall that lies wholly under a floor sprite crosses none of its sides
        return sprite.Sprite is MapFloorSprite floorSprite && Geometry2D.IsPointInPolygon(floorSprite, sprite.Offset, wall.PointA);
    }
}
