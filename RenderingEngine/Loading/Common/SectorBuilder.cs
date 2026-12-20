using SoftwareRendererModels.FixedState;
using System.Numerics;

namespace RenderingEngine.Loading.Common;

// AI Assisted
// mutable while a map loads. Build() produces the read-only SectorDefinition with its walls.
internal sealed class SectorBuilder
{
    public required int Id { get; set; }
    public required MapSectorSettings Settings { get; set; }
    public List<LineBuilder> Walls { get; } = [];
    public required int Floor { get; set; }
    public required int Ceiling { get; set; }
    public required TextureInfoBuilder FloorTexture { get; set; }
    public required TextureInfoBuilder CeilingTexture { get; set; }
    public required short FloorShade { get; set; }
    public required short CeilingShade { get; set; }
    public float? RotationCeiling { get; set; }
    public float? RotationFloor { get; set; }
    public float? CeilingSlope { get; set; }
    public float? FloorSlope { get; set; }
    public MirrorInfo? Mirror { get; set; }
    public Vector2? FlatAlignPoint { get; set; }

    public SectorDefinition Build()
    {
        var sector = new SectorDefinition
        {
            Id = Id,
            Settings = Settings,
            Floor = Floor,
            Ceiling = Ceiling,
            FloorTexture = FloorTexture.Build(),
            CeilingTexture = CeilingTexture.Build(),
            FloorShade = FloorShade,
            CeilingShade = CeilingShade,
            RotationCeiling = RotationCeiling,
            RotationFloor = RotationFloor,
            CeilingSlope = CeilingSlope,
            FloorSlope = FloorSlope,
            Mirror = Mirror,
            FlatAlignPoint = FlatAlignPoint
        };

        foreach (LineBuilder wall in Walls)
        {
            sector.Walls.Add(wall.Build());
        }

        return sector;
    }
}
