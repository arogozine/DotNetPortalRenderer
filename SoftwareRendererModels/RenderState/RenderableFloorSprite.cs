using SoftwareRendererModels.FixedState;
using System.Numerics;

namespace SoftwareRendererModels.RenderState;

public sealed class RenderableFloorSprite : RenderableSprite
{
    public Vector2 PointC => ((FloorSprite)Sprite).PointC + Offset;
    public Vector2 PointD => ((FloorSprite)Sprite).PointD + Offset;

    public bool OneSided => ((FloorSprite)Sprite).OneSided;
    public bool VisibleFromBelow => ((FloorSprite)Sprite).VisibleFromBelow;

}
