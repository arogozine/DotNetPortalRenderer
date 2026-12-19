using System.Numerics;

namespace SoftwareRendererModels.FixedState;

public sealed class FloorSprite : SpriteDefinition
{
    public Vector2 PointC { get; set; }
    public Vector2 PointD { get; set; }

    // AI Assisted
    public bool OneSided { get; init; }
    public bool VisibleFromBelow { get; init; }
}
