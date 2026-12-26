using SoftwareRendererModels.Map;
using Loading.Common;
using RenderingEngine.Rendering;
using RenderingEngine.Rendering.Mirrors;
using System.Numerics;

namespace Tests.RenderingEngine.Rendering;

// AI Assisted
// builds sectors with wall indices that never repeat, so any of them can share a WallFrameBuffer
internal static class TestSectors
{
    private static int _nextWallIndex;

    public static int NextWallIndex() => Interlocked.Increment(ref _nextWallIndex) - 1;

    /// <summary>from 0 to 128, unlit and without textures</summary>
    public static readonly SectorState Flat = new(
        Floor: 0f, Ceiling: 128f, FloorTexture: null!, CeilingTexture: null!, FloorShade: 0, CeilingShade: 0, WallShade: 0,
        FloorSlope: null, CeilingSlope: null, FloorRotation: null, CeilingRotation: null, Settings: MapSectorSettings.None);

    /// <summary>a single sector, whose state is at the index of its id</summary>
    public static (MapSector Sector, SectorState State) Build(SectorBuilder builder) => (BuildGeometry(builder, builder.Id), builder.BuildState());

    public static MapSector BuildGeometry(SectorBuilder builder, int stateId)
    {
        int wallIndex = Interlocked.Add(ref _nextWallIndex, builder.Walls.Count) - builder.Walls.Count;
        return builder.Build(stateId, ref wallIndex);
    }

    /// <summary>a table of real sectors at the indices of their ids</summary>
    public static SectorTable Table(params (MapSector Sector, SectorState State)[] sectors) =>
        Table([.. sectors.Select(static s => (s.Sector, s.State, 0))]);

    /// <summary>a table of real sectors that are all <see cref="Flat"/></summary>
    public static SectorTable Table(params MapSector[] sectors) => Table([.. sectors.Select(static s => (s, Flat, 0))]);

    /// <summary>a table of flat sectors that belong to the given views, 0 for the real map</summary>
    public static SectorTable TableOfViews(params (MapSector Sector, int ViewId)[] sectors) =>
        Table([.. sectors.Select(static s => (s.Sector, Flat, s.ViewId))]);

    private static SectorTable Table((MapSector Sector, SectorState State, int ViewId)[] entries)
    {
        int length = entries.Length == 0 ? 0 : entries.Max(static e => e.Sector.Id) + 1;
        var sectors = new MapSector[length];
        var states = new SectorState[length];
        var mirrors = new MirrorInfo?[length];

        foreach ((MapSector sector, SectorState state, int viewId) in entries)
        {
            sectors[sector.Id] = sector;
            states[sector.StateId] = state;
            mirrors[sector.Id] = viewId == 0 ? null : new MirrorInfo { ViewId = viewId, InverseTransform = Matrix3x2.Identity };
        }

        return new SectorTable(sectors, states, mirrors);
    }
}
