using SoftwareRendererModels.FixedState;

namespace RenderingEngine.Loading.Common;

// AI Assisted
// mutable while a map loads. Build() produces the read-only LineDefinition.
internal sealed class LineBuilder
{
    public required int Id { get; set; }
    public required LineVector PointA { get; set; }
    public required LineVector PointB { get; set; }
    public required int? SectorTo { get; set; }

    public required TextureInfoBuilder? UpperTexture { get; set; }
    public required TextureInfoBuilder? MiddleTexture { get; set; }
    public required TextureInfoBuilder? LowerTexture { get; set; }

    public bool TwoSided { get; set; }
    public bool IsMirror { get; set; }
    public bool IsOneWay { get; set; }
    public bool Traversable { get; set; }

    public required short UpperShade { get; set; }
    public required short LowerShade { get; set; }

    public LineDefinition Build() => new()
    {
        Id = Id,
        PointA = PointA,
        PointB = PointB,
        SectorTo = SectorTo,
        UpperTexture = UpperTexture?.Build(),
        MiddleTexture = MiddleTexture?.Build(),
        LowerTexture = LowerTexture?.Build(),
        TwoSided = TwoSided,
        IsMirror = IsMirror,
        IsOneWay = IsOneWay,
        Traversable = Traversable,
        UpperShade = UpperShade,
        LowerShade = LowerShade
    };
}
