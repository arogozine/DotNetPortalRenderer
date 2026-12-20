using System.Diagnostics;
using System.Numerics;

namespace SoftwareRendererModels.FixedState;

// AI Assisted
[DebuggerDisplay("Id = {Id}, Texture = {Texture.Name}")]
public class SpriteDefinition
{
    public required int Id { get; init; }
    public int SectorId { get; init; }
    public required Vector2 Location { get; init; }
    public Vector2 PointA { get; init; }
    public Vector2 PointB { get; init; }
    public required float Angle { get; init; }
    public required float Height { get; init; }
    public required GameTextureInfo Texture { get; init; }
    public GameSpriteAnimation? AnimationAngle { get; init; }

    // the world angle (counter-clockwise from +X) the sprite faces, used to pick its view
    public float Facing { get; init; }
    public float Length { get; init; }
    public short? Shade { get; init; }
}