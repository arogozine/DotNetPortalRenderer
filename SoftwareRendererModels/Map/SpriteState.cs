using System.Numerics;

namespace SoftwareRendererModels.Map;

/// <summary>
/// the values of a sprite that can change while playing.
/// AI Assisted
/// </summary>
/// <param name="SectorId">the sector that <paramref name="Location"/> is in, or -1 when it is in none</param>
/// <param name="Height">relative to the floor of the sector</param>
public readonly record struct SpriteState(
    MapSprite Sprite,
    Vector2 Location, int SectorId,
    float Height,
    bool Visible)
{
    /// <summary>how far the sprite has moved from where its points were computed</summary>
    public Vector2 Offset => Location - Sprite.Origin;

    public Vector2 PointA => Sprite.PointA + Offset;
    public Vector2 PointB => Sprite.PointB + Offset;
}
