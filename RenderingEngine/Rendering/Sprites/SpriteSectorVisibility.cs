using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Geometry;
using RenderingEngine.Rendering.Memory;

namespace RenderingEngine.Rendering.Sprites;

/// <summary>
/// Keeps the sprites that reach into a rendered sector. A sprite can be wider than the sector it stands in,
/// so the sectors are followed through the portals the sprite reaches. Nothing is cached between calls,
/// as sprites and walls may move.
/// AI Assisted.
/// </summary>
internal sealed class SpriteSectorVisibility
{
    private const int MaxFootprintPoints = 4;

    public readonly record struct Bounds(Vector2 Min, Vector2 Max);

    private readonly SpriteFrameBuffer _frames;
    private readonly HashSet<int> _visited = [];
    private readonly Stack<int> _pending = new();

    public SpriteSectorVisibility(SpriteFrameBuffer frames)
    {
        _frames = frames;
    }

    /// <param name="sprites">sprites whose frames are up to date with where they are</param>
    /// <param name="sectors">the sectors of the map</param>
    /// <param name="renderedSectors">ids of the sectors that were drawn</param>
    /// <param name="billboardAxis">the direction in the map along which the basic sprites are spread</param>
    public Span<RenderableSprite> FilterOutSpritesInHiddenSectors(
        Span<RenderableSprite> sprites,
        ReadOnlySpan<RenderableSector> sectors,
        IReadOnlySet<int> renderedSectors,
        Vector2 billboardAxis)
    {
        Bounds bounds = BoundsOf(sectors, renderedSectors);
        int j = 0;

        for (int i = 0; i < sprites.Length; i++)
        {
            RenderableSprite sprite = sprites[i];

            if (MayReach(sprite, in bounds, renderedSectors, billboardAxis) && IsVisible(sprite, sectors, renderedSectors, billboardAxis))
            {
                sprites[j++] = sprite;
            }
        }

        return sprites[..j];
    }

    public bool IsVisible(
        RenderableSprite sprite,
        ReadOnlySpan<RenderableSector> sectors,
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
        footprint = footprint[..Footprint(sprite, billboardAxis, footprint)];

        _visited.Clear();
        _pending.Clear();
        _ = _visited.Add(origin);
        _pending.Push(origin);

        while (_pending.TryPop(out int sectorId))
        {
            foreach (RenderableWall wall in sectors[sectorId].Walls)
            {
                // a mirror shows a copy of a sector, it does not lead anywhere
                if (!wall.IsPortal || wall.IsMirror)
                {
                    continue;
                }

                int neighbor = wall.Neighbor!.Value;

                if (_visited.Contains(neighbor) || !Reaches(sprite, footprint, wall))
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
    public static Bounds BoundsOf(ReadOnlySpan<RenderableSector> sectors, IReadOnlySet<int> renderedSectors)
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

        static void Include(RenderableSector sector, ref Vector2 min, ref Vector2 max)
        {
            foreach (RenderableWall wall in sector.Walls)
            {
                min = Vector2.Min(min, Vector2.Min(wall.PointA, wall.PointB));
                max = Vector2.Max(max, Vector2.Max(wall.PointA, wall.PointB));
            }
        }
    }

    /// <summary>a cheap test to run before <see cref="IsVisible"/>. False means the sprite is not visible.</summary>
    public bool MayReach(RenderableSprite sprite, in Bounds bounds, IReadOnlySet<int> renderedSectors, Vector2 billboardAxis)
    {
        if (renderedSectors.Contains(sprite.SectorId))
        {
            return true;
        }

        Span<Vector2> footprint = stackalloc Vector2[MaxFootprintPoints];
        int count = Footprint(sprite, billboardAxis, footprint);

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
    private int Footprint(RenderableSprite sprite, Vector2 billboardAxis, Span<Vector2> footprint)
    {
        ref SpriteFrame frame = ref _frames.For(sprite);

        if (sprite is RenderableFloorSprite floorSprite)
        {
            footprint[0] = frame.PointA;
            footprint[1] = frame.PointB;
            footprint[2] = floorSprite.PointD;
            footprint[3] = floorSprite.PointC;
            return 4;
        }

        if (sprite is RenderableWallSprite)
        {
            footprint[0] = frame.PointA;
            footprint[1] = frame.PointB;
        }
        else
        {
            (float width, _) = frame.Texture.GetScaledDimensions();
            Vector2 halfWidth = billboardAxis * (width * 0.5f);

            footprint[0] = sprite.Location - halfWidth;
            footprint[1] = sprite.Location + halfWidth;
        }

        return 2;
    }

    private static bool Reaches(RenderableSprite sprite, ReadOnlySpan<Vector2> footprint, RenderableWall wall)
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
        return sprite is RenderableFloorSprite floorSprite && Geometry2D.IsPointInPolygon(floorSprite, wall.PointA);
    }
}
