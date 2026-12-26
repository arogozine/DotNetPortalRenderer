using SoftwareRendererModels.Assets;
using System.Diagnostics;
using System.Numerics;

namespace SoftwareRendererModels.Map;

/// <summary>
/// what a sprite looks like. This type is a face sprite, which turns to the viewer.
/// Where it is can change, and is in its <see cref="SpriteState"/>.
/// AI Assisted
/// </summary>
[DebuggerDisplay("Id = {Id}, Texture = {Texture.Name}")]
public class MapSprite
{
    public required int Id { get; init; }

    /// <summary>the location that the points of the sprite were computed around</summary>
    public required Vector2 Origin { get; init; }

    public Vector2 PointA { get; init; }
    public Vector2 PointB { get; init; }
    public required float Angle { get; init; }
    public required GameTextureInfo Texture { get; init; }
    public GameSpriteAnimation? AnimationAngle { get; init; }

    // the world angle (counter-clockwise from +X) the sprite faces, used to pick its view
    public float Facing { get; init; }
    public float Length { get; init; }

    /// <summary>null when the sprite is lit by its sector</summary>
    public short? Shade { get; init; }
}

/// <summary>AI Assisted</summary>
public sealed class MapWallSprite : MapSprite
{
    public bool TwoSided { get; init; }
}

/// <summary>AI Assisted</summary>
public sealed class MapFloorSprite : MapSprite
{
    public Vector2 PointC { get; init; }
    public Vector2 PointD { get; init; }

    public bool OneSided { get; init; }
    public bool VisibleFromBelow { get; init; }
}
