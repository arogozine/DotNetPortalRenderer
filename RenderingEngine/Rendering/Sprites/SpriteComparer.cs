using System.Numerics;

namespace RenderingEngine.Rendering.Sprites;

/// <summary>The values a sprite is ordered by, copied out of the frame buffer so the sort does not touch it. AI Assisted.</summary>
internal readonly record struct SpriteOrderKey
{
    public SpriteInstance Sprite { get; init; }
    public int Id { get; init; }
    /// <summary>a floor sprite, which lies in the plane at <see cref="Bottom"/></summary>
    public bool IsFlat { get; init; }
    public float Depth { get; init; }
    /// <summary>heights relative to the eye</summary>
    public float Bottom { get; init; }
    public float Top { get; init; }
    /// <summary>the ends of an upright sprite in camera space</summary>
    public Vector2 A { get => _a; init { _a = value; Length = Vector2.Distance(value, _b); } }
    public Vector2 B { get => _b; init { _b = value; Length = Vector2.Distance(_a, value); } }
    /// <summary>the distance from <see cref="A"/> to <see cref="B"/></summary>
    public float Length { get; private init; }
    private readonly Vector2 _a;
    private readonly Vector2 _b;
    public int XLeft { get; init; }
    public int XRight { get; init; }
    /// <summary>the portal layers that draw the sprite</summary>
    public int NearLayer { get; init; }
    public int FarLayer { get; init; }
}

// AI Assisted
internal sealed class SpriteComparer : IComparer<SpriteOrderKey>
{
    private SpriteComparer() { }

    public readonly static SpriteComparer Instance = new();

    public int Compare(SpriteOrderKey x, SpriteOrderKey y)
    {
        // far to near by depth of the centre, like Build. At equal depth the sprite
        // whose bottom is closest to eye height is drawn last (on top), then by id.
        if (x.Depth != y.Depth)
        {
            return x.Depth > y.Depth ? -1 : 1;
        }

        float xHeight = MathF.Abs(x.Bottom);
        float yHeight = MathF.Abs(y.Bottom);

        if (xHeight != yHeight)
        {
            return xHeight > yHeight ? -1 : 1;
        }

        return x.Id.CompareTo(y.Id);
    }
}
