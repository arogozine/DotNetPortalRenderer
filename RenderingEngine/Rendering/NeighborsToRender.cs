using SoftwareRendererModels.Map;
using RenderingEngine.Rendering.Walls;

namespace RenderingEngine.Rendering;

// AI Assisted
[DebuggerDisplay("SectorId = {Sector.Id}")]
internal sealed class NeighborsToRender
{

    /// <summary>
    /// the sector to render. A mirrored copy when the entry was reached through a mirror.
    /// </summary>
    public MapSector Sector { get; private set; } = null!;

    public RenderablePortalWall? RenderableWall { get; private set; }
    public ArraySegment<MapWall> ParentWalls { get; private set; } = ArraySegment<MapWall>.Empty;

    [MemberNotNull(nameof(Sector))]
    public void Initialize(MapSector sector)
    {
        Sector = sector;
        RenderableWall = null;
    }

    [MemberNotNull(nameof(RenderableWall))]
    public void Initialize(ArraySegment<MapWall> parentWalls, RenderablePortalWall renderableWall, MapSector sector)
    {
        ParentWalls = parentWalls;

        Sector = sector;
        RenderableWall = renderableWall;
    }

    public void Reset()
    {
        Sector = null!;
        RenderableWall = null;
        ParentWalls = ArraySegment<MapWall>.Empty;
    }
}
