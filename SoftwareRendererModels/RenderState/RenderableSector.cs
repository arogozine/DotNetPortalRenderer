using SoftwareRendererModels.FixedState;
using System.Diagnostics;

namespace SoftwareRendererModels.RenderState;

[DebuggerDisplay("Id = {Id}")]
public sealed class RenderableSector
{
    public required SectorDefinition Definition { get; init; }
    public required RenderableWall[] Walls { get; init; }

    public int Id => Definition.Id;
    public GameTextureInfo FloorTexture => Definition.FloorTexture;
    public GameTextureInfo CeilingTexture => Definition.CeilingTexture;
    public MapSectorSettings Settings => Definition.Settings;
    public int Floor => Definition.Floor;
    public int Ceiling => Definition.Ceiling;
    public short FloorShade => Definition.FloorShade;
    public short CeilingShade => Definition.CeilingShade;
    public float? RotationFloor => Definition.RotationFloor;
    public float? RotationCeiling => Definition.RotationCeiling;
    public float? CeilingSlope => Definition.CeilingSlope;
    public float? FloorSlope => Definition.FloorSlope;
}
