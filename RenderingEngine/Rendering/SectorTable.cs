using RenderingEngine.Rendering.Mirrors;
using SoftwareRendererModels.Map;

namespace RenderingEngine.Rendering;

/// <summary>
/// the sectors a frame reads: the real ones, then the mirrored copies. The id of a sector is its index.
/// It refers to the live arrays, as copies are still added between depths.
/// AI Assisted
/// </summary>
internal readonly struct SectorTable
{
    private readonly MapSector[] _sectors;
    private readonly SectorState[] _states;
    private readonly MirrorInfo?[] _mirrors;

    /// <param name="states">by <see cref="MapSector.StateId"/></param>
    /// <param name="mirrors">by <see cref="MapSector.Id"/>, null for real sectors</param>
    public SectorTable(MapSector[] sectors, SectorState[] states, MirrorInfo?[] mirrors)
    {
        _sectors = sectors;
        _states = states;
        _mirrors = mirrors;
    }

    public MapSector this[int id] => _sectors[id];

    /// <summary>the sectors without their state</summary>
    public ReadOnlySpan<MapSector> Geometry => _sectors;

    /// <summary>the current values of a sector. A mirrored copy has those of the sector it was made from.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ref readonly SectorState StateOf(MapSector sector) => ref _states[sector.StateId];

    /// <summary>the current values of the sector behind a portal wall</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ref readonly SectorState StateBehind(MapWall wall) => ref StateOf(_sectors[wall.Neighbor!.Value]);

    /// <summary>null for a real sector</summary>
    public MirrorInfo? MirrorOf(MapSector sector) => _mirrors[sector.Id];

    /// <summary>the mirrored view the sector belongs to. 0 for the real map.</summary>
    public int ViewIdOf(MapSector sector) => _mirrors[sector.Id]?.ViewId ?? 0;
}
