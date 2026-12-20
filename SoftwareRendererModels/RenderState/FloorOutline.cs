using System.Numerics;
using System.Runtime.CompilerServices;

namespace SoftwareRendererModels.RenderState;

/// <summary>
/// AI Assisted: the clipped and projected outline of one floor sprite in one view. Kept in <see cref="RenderingEngine.Rendering.Memory.SpriteFrameBuffer"/>, next to its <see cref="SpriteFrame"/>.
/// </summary>
public struct FloorOutline
{
    /// <summary>AI Assisted: a rectangle clipped to the view can have at most this many corners</summary>
    public const int MaxPoints = 8;

    public int PointCount;

    /// <summary>Quad clipped to the view frustum, in camera space (x, depth)</summary>
    public PointBuffer ClippedPoints;

    /// <summary>The clipped quad projected to the screen (x, y)</summary>
    public PointBuffer ScreenPoints;
}

[InlineArray(FloorOutline.MaxPoints)]
public struct PointBuffer
{
    private Vector2 _element;
}
