using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Loading;
using RenderingEngine.Rendering.Memory;

namespace RenderingEngine.Rendering.Mirrors;

// AI Assisted
/// <summary>
/// the sectors of the map plus the mirrored copies of them. A mirror shows the sectors behind the viewer, so
/// looking through one leads into a copy of a real sector whose geometry is moved into the mirrored view: its walls are
/// real <see cref="LineDefinition"/>s (reflected, with their winding and wall textures reversed) and the sector remembers how its
/// floor and ceiling textures map back to the real sector. The renderer then treats copies like any other sector.
/// Looking into a mirror from inside a mirrored view creates the next view, so mirrors can be nested.
///
/// Copies are created when first needed and kept between frames (the map never changes), in a table that is
/// cleared as a whole when it fills up. Sectors are only added from the thread that builds the render queue, never
/// while the render threads read.
/// </summary>
internal sealed class MirroredSectorTable
{
    private readonly RenderableSector[] _real;
    private readonly int _realCount;
    private readonly RenderableSector[] _table;
    private readonly (MirrorView View, int SectorId)[] _slots;
    private readonly Dictionary<(int ViewId, int SectorId), int> _slotOf = [];
    private readonly WallFrameBuffer _walls;
    private readonly MirrorViewRegistry _views = new();
    private readonly MirroredViewSprites _sprites = new();
    private int _used;

    public MirroredSectorTable(RenderableSector[] realSectors, WallFrameBuffer walls,
        int capacity = EngineConstants.MaxMirroredSectors)
    {
        _real = realSectors;
        _realCount = realSectors.Length;
        _walls = walls;
        _table = new RenderableSector[_realCount + capacity];
        _slots = new (MirrorView, int)[capacity];

        Array.Copy(realSectors, _table, _realCount);
    }

    /// <summary>
    /// Real sectors, then the mirrored copies. The id of a sector is its index.
    /// </summary>
    public RenderableSector[] Table => _table;  // every slot in use is filled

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
    public RenderableSector? EnterNeighbor(RenderableWall portalWall)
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

        RenderableSector sector = Materialize(slot);

        (MirrorView view, int sectorId) = _slots[slot - _realCount];
        _sprites.Record(view, sectorId);

        return sector;
    }

    /// <summary>
    /// The index in <see cref="Table"/> of the sector a portal wall leads into, or -1 when the table is full
    /// </summary>
    private int ResolveSlot(RenderableWall portalWall)
    {
        Debug.Assert(portalWall.Neighbor != null);

        int id = portalWall.Neighbor.Value;

        if (portalWall.Sector.Definition.Mirror is null && portalWall.IsMirror)
        {
            // a mirror of the real map shows the sector it is in, as seen in the first view
            return Reserve(_views.GetView(null, portalWall.Line), id);
        }

        return id;
    }

    private RenderableSector Materialize(int slot)
    {
        RenderableSector sector = _table[slot] ?? Build(slot);

        // the walls of the sector read their neighbors while rendering
        foreach (LineDefinition line in sector.Definition.Walls)
        {
            if (line.SectorTo is { } neighbor && neighbor >= _realCount && _table[neighbor] is null)
            {
                _ = Build(neighbor);
            }
        }

        return sector;
    }

    public void Reset()
    {
        Array.Clear(_table, _realCount, _used);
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

    private RenderableSector Build(int slot)
    {
        (MirrorView view, int sectorId) = _slots[slot - _realCount];

        SectorDefinition source = _real[sectorId].Definition;
        bool flipped = view.Flipped;

        var copy = new SectorDefinition
        {
            Id = slot,
            Settings = source.Settings,
            Floor = source.Floor,
            Ceiling = source.Ceiling,
            FloorTexture = source.FloorTexture,
            CeilingTexture = source.CeilingTexture,
            FloorShade = source.FloorShade,
            CeilingShade = source.CeilingShade,
            RotationCeiling = source.RotationCeiling,
            RotationFloor = source.RotationFloor,
            CeilingSlope = source.CeilingSlope,
            FloorSlope = source.FloorSlope,
            Mirror = new MirrorInfo { SourceSectorId = source.Id, ViewId = view.Id, InverseTransform = view.InverseTransform },
            FlatAlignPoint = source.FlatAlignPoint ?? source.Walls[0].PointA.Point
        };

        foreach (LineDefinition line in source.Walls)
        {
            copy.Walls.Add(MirrorLine(line, view, flipped, sectorId));
        }

        RenderableSector sector = GameRenderStateLoader.ParseMapSector(copy, _walls.AcquireCopy);
        _table[slot] = sector;

        return sector;
    }

    /// <summary>
    /// Reflects a line into <paramref name="view"/>. A reflection reverses the winding, so the endpoints are swapped to keep the
    /// clockwise winding the wall culling expects, and the textures then measure from the other end of the wall.
    /// </summary>
    private LineDefinition MirrorLine(LineDefinition line, MirrorView view, bool flipped, int sectorId)
    {
        Matrix3x2 transform = view.Transform;

        var a = new LineVector(line.PointA.Id, Vector2.Transform(line.PointA.Point, transform));
        var b = new LineVector(line.PointB.Id, Vector2.Transform(line.PointB.Point, transform));

        if (flipped)
        {
            (a, b) = (b, a);
        }

        GameTextureInfo? upperTexture = flipped ? line.UpperTexture?.WithMirroredX() : line.UpperTexture;
        GameTextureInfo? middleTexture = flipped ? line.MiddleTexture?.WithMirroredX() : line.MiddleTexture;
        GameTextureInfo? lowerTexture = flipped ? line.LowerTexture?.WithMirroredX() : line.LowerTexture;

        int? sectorTo = line.SectorTo is { } neighbor ? MirrorNeighbor(line, view, sectorId, neighbor, a, b) : null;

        // a portal downgraded to a plain wall must still have a middle texture to draw
        if (line.SectorTo is not null && sectorTo is null)
        {
            middleTexture ??= upperTexture ?? lowerTexture;
        }

        return new LineDefinition
        {
            Id = line.Id,
            PointA = a,
            PointB = b,
            SectorTo = sectorTo,
            UpperTexture = upperTexture,
            MiddleTexture = middleTexture,
            LowerTexture = lowerTexture,
            TwoSided = line.TwoSided,
            IsMirror = line.IsMirror,
            IsOneWay = line.IsOneWay && sectorTo is not null,
            Traversable = line.Traversable,
            UpperShade = line.UpperShade,
            LowerShade = line.LowerShade
        };
    }

    private int? MirrorNeighbor(LineDefinition line, MirrorView view, int sectorId, int sectorTo, LineVector a, LineVector b)
    {
        if (line.IsMirror)
        {
            // a mirror shows the sector it is in, which is what the first level reads from Neighbor
            Debug.Assert(sectorTo == sectorId);

            // looking into this mirror from inside the view creates the next one; past the limit it is a plain wall
            MirrorView next = _views.GetView(view, line.Id, a, b);
            int slot = next.ReflectionCount > EngineConstants.MaxMirrorReflections ? -1 : Reserve(next, sectorId);
            return slot < 0 ? null : slot;
        }

        int plainSlot = Reserve(view, sectorTo);
        return plainSlot < 0 ? null : plainSlot;
    }
}
