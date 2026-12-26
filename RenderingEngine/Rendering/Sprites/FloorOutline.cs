using System.Numerics;
using RenderingEngine.Rendering.Memory;

namespace RenderingEngine.Rendering.Sprites;

/// <summary>
/// The clipped and projected outline of one floor sprite in one view. Kept in <see cref="SpriteFrameBuffer"/>, next to its <see cref="SpriteFrame"/>.
/// AI Assisted
/// </summary>
internal struct FloorOutline
{
    /// <summary>a rectangle clipped to the view can have at most this many corners</summary>
    public const int MaxPoints = 8;

    public int PointCount;

    /// <summary>Quad clipped to the view frustum, in camera space (x, depth)</summary>
    public PointBuffer ClippedPoints;

    /// <summary>The clipped quad projected to the screen (x, y)</summary>
    public PointBuffer ScreenPoints;
}

[InlineArray(FloorOutline.MaxPoints)]
internal struct PointBuffer
{
    private Vector2 _element;
}
