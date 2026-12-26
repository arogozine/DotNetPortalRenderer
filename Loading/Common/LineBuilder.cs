using SoftwareRendererModels.Map;
using System.Numerics;

namespace Loading.Common;

// AI Assisted
// mutable while a map loads. Build() produces the read-only MapWall.
internal sealed class LineBuilder
{
    public required int Id { get; set; }
    public required Vector2 PointA { get; set; }
    public required Vector2 PointB { get; set; }
    public required int? SectorTo { get; set; }

    public required TextureInfoBuilder? UpperTexture { get; set; }
    public required TextureInfoBuilder? MiddleTexture { get; set; }
    public required TextureInfoBuilder? LowerTexture { get; set; }

    public bool TwoSided { get; set; }
    public bool IsMirror { get; set; }
    public bool IsOneWay { get; set; }
    public bool Traversable { get; set; }

    /// <summary>of the upper and middle texture. Null when they are lit by the sector.</summary>
    public required short? UpperShade { get; set; }
    /// <summary>null when the lower texture is lit by the sector</summary>
    public required short? LowerShade { get; set; }

    /// <param name="index">position among the walls of the map</param>
    public MapWall Build(int index) => new()
    {
        Id = Id,
        Index = index,
        PointA = PointA,
        PointB = PointB,
        Neighbor = SectorTo,
        UpperTexture = UpperTexture?.Build(),
        MiddleTexture = MiddleTexture?.Build(),
        LowerTexture = LowerTexture?.Build(),
        TwoSided = TwoSided,
        IsMirror = IsMirror,
        IsOneWay = IsOneWay,
        Traversable = Traversable,
        Shade = UpperShade,
        LowerShade = LowerShade
    };
}
