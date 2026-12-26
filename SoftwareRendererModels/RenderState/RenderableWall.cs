using SoftwareRendererModels.FixedState;
using System.Diagnostics;
using System.Numerics;

namespace SoftwareRendererModels.RenderState;

[DebuggerDisplay("Id = {Id}")]
public sealed class RenderableWall
{
    public required LineDefinition Line { get; init; }
    public required RenderableSector Sector { get; init; }
    public int? Neighbor => Line.SectorTo;

    public int Id => Line.Id;
    public GameTextureInfo? UpperTexture => Line.UpperTexture;
    public GameTextureInfo? MiddleTexture => Line.MiddleTexture;
    public GameTextureInfo? LowerTexture => Line.LowerTexture;
    public Vector2 PointA => Line.PointA;
    public Vector2 PointB => Line.PointB;
    public int? SectorTo => Line.SectorTo;
    public short? Shade => Line.UpperShade;
    public short? LowerShade => Line.LowerShade;
    public bool TwoSided => Line.TwoSided;
    public bool IsMirror => Line.IsMirror;
    public bool IsOneWay => Line.IsOneWay;
    public bool IsPortal => Neighbor.HasValue;
    public bool Traversable => Line.Traversable;

    /// <summary>
    /// Position in the renderer's <c>WallFrameBuffer</c>. Map walls are at or above zero, walls of mirrored copies below zero.
    /// </summary>
    public required int Index { get; init; }
}
