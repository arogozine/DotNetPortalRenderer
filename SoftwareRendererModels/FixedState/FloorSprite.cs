using System.Numerics;

namespace SoftwareRendererModels;

public sealed class FloorSprite : Sprite
{
    public Vector2 PointC { get; set; }
    public Vector2 PointD { get; set; }

    // AI Assisted
    public bool OneSided { get; init; }
    public bool VisibleFromBelow { get; init; }
}
