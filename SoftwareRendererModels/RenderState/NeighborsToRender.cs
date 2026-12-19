using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

namespace SoftwareRendererModels;

[DebuggerDisplay("SectorId = {Sector.Id}")]
public sealed class NeighborsToRender : IRenderState
{

    /// <summary>
    /// AI Assisted: the sector to render. A mirrored copy when the entry was reached through a mirror.
    /// </summary>
    public RenderableSector Sector { get; private set; } = null!;

    public RenderablePortalWall? RenderableWall { get; private set; }
    public Tooling.ArraySegment<RenderableWall> ParentWalls { get; private set; } = Tooling.ArraySegment<RenderableWall>.Empty;

    [MemberNotNull(nameof(Sector))]
    public void Initialize(RenderableSector sector)
    {
        Sector = sector;
        RenderableWall = null;
    }

    [MemberNotNull(nameof(RenderableWall))]
    public void Initialize(Tooling.ArraySegment<RenderableWall> parentWalls, RenderablePortalWall renderableWall, RenderableSector sector)
    {
        ParentWalls = parentWalls;

        Sector = sector;
        RenderableWall = renderableWall;
    }

    public void Reset()
    {
        Sector = null!;
        RenderableWall = null;
        ParentWalls = Tooling.ArraySegment<RenderableWall>.Empty;
    }
}
