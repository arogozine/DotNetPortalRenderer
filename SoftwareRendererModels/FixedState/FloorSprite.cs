using System.Numerics;

namespace SoftwareRendererModels.FixedState;

// AI Assisted
public sealed class FloorSprite : SpriteDefinition
{
    public Vector2 PointC { get; init; }
    public Vector2 PointD { get; init; }

    public bool OneSided { get; init; }
    public bool VisibleFromBelow { get; init; }
}
