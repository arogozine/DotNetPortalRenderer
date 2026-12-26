using SoftwareRendererModels.RenderState;
using RenderingEngine.Rendering.Walls;

namespace RenderingEngine.Rendering;

// AI Assisted
[DebuggerDisplay("SectorId = {Sector.Id}")]
internal sealed class NeighborsToRender
{

    /// <summary>
    /// the sector to render. A mirrored copy when the entry was reached through a mirror.
    /// </summary>
    public RenderableSector Sector { get; private set; } = null!;

    public RenderablePortalWall? RenderableWall { get; private set; }
    public ArraySegment<RenderableWall> ParentWalls { get; private set; } = ArraySegment<RenderableWall>.Empty;

    [MemberNotNull(nameof(Sector))]
    public void Initialize(RenderableSector sector)
    {
        Sector = sector;
        RenderableWall = null;
    }

    [MemberNotNull(nameof(RenderableWall))]
    public void Initialize(ArraySegment<RenderableWall> parentWalls, RenderablePortalWall renderableWall, RenderableSector sector)
    {
        ParentWalls = parentWalls;

        Sector = sector;
        RenderableWall = renderableWall;
    }

    public void Reset()
    {
        Sector = null!;
        RenderableWall = null;
        ParentWalls = ArraySegment<RenderableWall>.Empty;
    }
}
