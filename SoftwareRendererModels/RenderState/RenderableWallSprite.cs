using SoftwareRendererModels.FixedState;

namespace SoftwareRendererModels.RenderState;

public sealed class RenderableWallSprite : RenderableSprite
{
    public bool? TwoSided => ((WallSprite)Sprite).TwoSided;
}
