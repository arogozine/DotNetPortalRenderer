using SoftwareRendererModels.FixedState;
using System.Numerics;

namespace SoftwareRendererModels.RenderState;

public sealed class RenderableFloorSprite : RenderableSprite
{
    public Vector2 PointC => ((FloorSprite)Sprite).PointC;
    public Vector2 PointD => ((FloorSprite)Sprite).PointD;

    public Vector2 R3 { get; set; }
    public Vector2 R4 { get; set; }

    // AI Assisted
    public const int MaxPoints = 8;

    public bool OneSided => ((FloorSprite)Sprite).OneSided;
    public bool VisibleFromBelow => ((FloorSprite)Sprite).VisibleFromBelow;

    /// <summary>Quad clipped to the view frustum, in camera space (x, depth)</summary>
    public Vector2[] ClippedPoints { get; } = new Vector2[MaxPoints];

    /// <summary>The clipped quad projected to the screen (x, y)</summary>
    public Vector2[] ScreenPoints { get; } = new Vector2[MaxPoints];

    public int PointCount { get; set; }
}
