using SoftwareRendererModels.FixedState;
using System.Numerics;

namespace SoftwareRendererModels.RenderState;

public sealed class RenderableFloorSprite : RenderableSprite
{
    public Vector2 PointA => Sprite.PointA;
    public Vector2 PointB => Sprite.PointB;
    public Vector2 PointC => ((FloorSprite)Sprite).PointC;
    public Vector2 PointD => ((FloorSprite)Sprite).PointD;

    public bool OneSided => ((FloorSprite)Sprite).OneSided;
    public bool VisibleFromBelow => ((FloorSprite)Sprite).VisibleFromBelow;

}
