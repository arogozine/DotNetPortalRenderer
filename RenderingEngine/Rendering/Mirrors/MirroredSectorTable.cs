using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using System.Numerics;
using RenderingEngine.Rendering.Memory;

namespace RenderingEngine.Rendering.Mirrors;

// AI Assisted
/// <summary>
/// the sectors of the map plus the mirrored copies of them. A mirror shows the sectors behind the viewer, so
/// looking through one leads into a copy of a real sector whose geometry is moved into the mirrored view: its walls are
/// real <see cref="MapWall"/>s (reflected, with their winding and wall textures reversed) and <see cref="Mirrors"/> tells how its
/// floor and ceiling textures map back to the real sector. The renderer then treats copies like any other sector.
/// A copy has the <see cref="MapSector.StateId"/> of its source, so it always shows the current values of that sector.
/// Looking into a mirror from inside a mirrored view creates the next view, so mirrors can be nested.
///
/// Copies are created when first needed and kept between frames (the map never changes), in a table that is
/// cleared as a whole when it fills up. Sectors are only added from the thread that builds the render queue, never
/// while the render threads read.
/// </summary>
internal sealed class MirroredSectorTable
{
    private readonly MapSector[] _real;
    private readonly int _realCount;
    private readonly MapSector[] _table;
    private readonly MirrorInfo?[] _mirrors;
    private readonly (MirrorView View, int SectorId)[] _slots;
    private readonly Dictionary<(int ViewId, int SectorId), int> _slotOf = [];
    private readonly WallFrameBuffer _walls;
    private readonly MirrorViewRegistry _views = new();
    private readonly MirroredViewSprites _sprites = new();
    private int _used;

    public MirroredSectorTable(MapSector[] realSectors, WallFrameBuffer walls,
        int capacity = EngineConstants.MaxMirroredSectors)
    {
        _real = realSectors;
        _realCount = realSectors.Length;
        _walls = walls;
        _table = new MapSector[_realCount + capacity];
        _mirrors = new MirrorInfo?[_table.Length];
        _slots = new (MirrorView, int)[capacity];

        Array.Copy(realSectors, _table, _realCount);
    }

    /// <summary>
    /// Real sectors, then the mirrored copies. The id of a sector is its index.
    /// </summary>
    public MapSector[] Table => _table;  // every slot in use is filled

    /// <summary>
    /// How the sector at the same index of <see cref="Table"/> was mirrored. Null for real sectors.
    /// </summary>
    public MirrorInfo?[] Mirrors => _mirrors;

    /// <summary>
    /// Views that had sectors entered this frame
    /// </summary>
    public IReadOnlyList<MirrorView> FrameViews => _sprites.Views;

    /// <summary>
    /// Ids of the real sectors that were entered in <see cref="FrameViews"/>[index]. Sprites in them are drawn mirrored.
    /// </summary>
    public IReadOnlyList<HashSet<int>> FrameSectorIds => _sprites.SectorIds;

    public void BeginFrame()
    {
        if (_used > _slots.Length * 3 / 4)
        {
            Reset();
        }

        _sprites.BeginFrame();
    }

    /// <summary>
    /// Enters the sector a portal wall leads into: the neighbor, or a copy when the wall is a mirror or lies in a mirrored view.
    /// A copy is built if it does not exist yet, along with the copies its own walls lead to, and is recorded so its sprites
    /// are drawn mirrored. Null when the table is full.
    /// </summary>
    public MapSector? EnterNeighbor(MapWall portalWall)
    {
        int slot = ResolveSlot(portalWall);

        if (slot < 0)
        {
            return null;
        }

        if (slot < _realCount)
        {
            return _real[slot];
        }

        MapSector sector = Materialize(slot);

        (MirrorView view, int sectorId) = _slots[slot - _realCount];
        _sprites.Record(view, sectorId);

        return sector;
    }

    /// <summary>
    /// The index in <see cref="Table"/> of the sector a portal wall leads into, or -1 when the table is full
    /// </summary>
    private int ResolveSlot(MapWall portalWall)
    {
        Debug.Assert(portalWall.Neighbor != null);

        int id = portalWall.Neighbor.Value;

        if (_mirrors[portalWall.Sector.Id] is null && portalWall.IsMirror)
        {
            // a mirror of the real map shows the sector it is in, as seen in the first view
            return Reserve(_views.GetView(null, portalWall), id);
        }

        return id;
    }

    private MapSector Materialize(int slot)
    {
        MapSector sector = _table[slot] ?? Build(slot);

        // the walls of the sector read their neighbors while rendering
        foreach (MapWall wall in sector.Walls)
        {
            if (wall.Neighbor is { } neighbor && neighbor >= _realCount && _table[neighbor] is null)
            {
                _ = Build(neighbor);
            }
        }

        return sector;
    }

    public void Reset()
    {
        Array.Clear(_table, _realCount, _used);
        Array.Clear(_mirrors, _realCount, _used);
        Array.Clear(_slots, 0, _used);
        _slotOf.Clear();
        _views.Clear();
        _walls.ResetCopies();
        _used = 0;
    }

    private int Reserve(MirrorView view, int sectorId)
    {
        if (_slotOf.TryGetValue((view.Id, sectorId), out int slot))
        {
            return slot;
        }

        if (_used == _slots.Length)
        {
            return -1;
        }

        slot = _realCount + _used;
        _slots[_used++] = (view, sectorId);
        _slotOf.Add((view.Id, sectorId), slot);

        return slot;
    }

    private MapSector Build(int slot)
    {
        (MirrorView view, int sectorId) = _slots[slot - _realCount];

        MapSector source = _real[sectorId];
        var walls = new MapWall[source.Walls.Length];

        for (int i = 0; i < walls.Length; i++)
        {
            walls[i] = MirrorWall(source.Walls[i], view, sectorId);
        }

        var sector = new MapSector(slot, source.StateId, walls, source.FlatAlignPoint ?? source.Walls[0].PointA);
        _table[slot] = sector;
        _mirrors[slot] = new MirrorInfo { ViewId = view.Id, InverseTransform = view.InverseTransform };

        return sector;
    }

    /// <summary>
    /// Reflects a wall into <paramref name="view"/>. A reflection reverses the winding, so the endpoints are swapped to keep the
    /// clockwise winding the wall culling expects, and the textures then measure from the other end of the wall.
    /// </summary>
    private MapWall MirrorWall(MapWall wall, MirrorView view, int sectorId)
    {
        bool flipped = view.Flipped;
        Matrix3x2 transform = view.Transform;

        Vector2 a = Vector2.Transform(wall.PointA, transform);
        Vector2 b = Vector2.Transform(wall.PointB, transform);

        if (flipped)
        {
            (a, b) = (b, a);
        }

        GameTextureInfo? upperTexture = flipped ? wall.UpperTexture?.WithMirroredX() : wall.UpperTexture;
        GameTextureInfo? middleTexture = flipped ? wall.MiddleTexture?.WithMirroredX() : wall.MiddleTexture;
        GameTextureInfo? lowerTexture = flipped ? wall.LowerTexture?.WithMirroredX() : wall.LowerTexture;

        int? mirroredNeighbor = wall.Neighbor is { } neighbor ? MirrorNeighbor(wall, view, sectorId, neighbor, a, b) : null;

        // a portal downgraded to a plain wall must still have a middle texture to draw
        if (wall.IsPortal && mirroredNeighbor is null)
        {
            middleTexture ??= upperTexture ?? lowerTexture;
        }

        return wall with
        {
            Index = _walls.AcquireCopy(),
            PointA = a,
            PointB = b,
            Neighbor = mirroredNeighbor,
            UpperTexture = upperTexture,
            MiddleTexture = middleTexture,
            LowerTexture = lowerTexture,
            IsOneWay = wall.IsOneWay && mirroredNeighbor is not null
        };
    }

    private int? MirrorNeighbor(MapWall wall, MirrorView view, int sectorId, int neighbor, Vector2 a, Vector2 b)
    {
        if (wall.IsMirror)
        {
            // a mirror shows the sector it is in, which is what the first level reads from Neighbor
            Debug.Assert(neighbor == sectorId);

            // looking into this mirror from inside the view creates the next one; past the limit it is a plain wall
            MirrorView next = _views.GetView(view, wall.Id, a, b);
            int slot = next.ReflectionCount > EngineConstants.MaxMirrorReflections ? -1 : Reserve(next, sectorId);
            return slot < 0 ? null : slot;
        }

        int plainSlot = Reserve(view, neighbor);
        return plainSlot < 0 ? null : plainSlot;
    }
}
