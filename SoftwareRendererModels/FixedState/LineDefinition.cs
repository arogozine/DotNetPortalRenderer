using System.Diagnostics;

namespace SoftwareRendererModels.FixedState;

[DebuggerDisplay("Id = {Id}, SectorTo = {SectorTo}")]
public sealed record LineDefinition
{
    public required int Id { get; init; }
    public required LineVector PointA { get; init; }
    public required LineVector PointB { get; init; }
    public required int? SectorTo { get; init; }

    public required GameTextureInfo? UpperTexture { get; init; }
    public required GameTextureInfo? MiddleTexture { get; init; }
    public required GameTextureInfo? LowerTexture { get; init; }

    public bool TwoSided { get; init; }
    public bool IsMirror { get; init; }
    public bool IsOneWay { get; init; }  // two-sided, but drawn solid and not seen through
    public bool Traversable { get; init; }

    public required short UpperShade { get; init; }
    public required short LowerShade { get; init; }

}
