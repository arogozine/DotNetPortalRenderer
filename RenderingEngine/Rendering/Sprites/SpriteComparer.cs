using SoftwareRendererModels.RenderState;

namespace RenderingEngine.Rendering.Sprites;

// AI Assisted
/// <summary>the values a sprite is drawn by, read once per frame so the sort does not touch the frame buffer</summary>
internal readonly record struct SpriteDepthKey(float Depth, float Height, RenderableSprite Sprite);

// AI Assisted
internal sealed class SpriteComparer : IComparer<SpriteDepthKey>
{
    private SpriteComparer() { }

    public readonly static SpriteComparer Instance = new();

    public int Compare(SpriteDepthKey x, SpriteDepthKey y)
    {
        // far to near by depth of the centre, like Build. At equal depth the sprite
        // whose height is closest to the eye is drawn last (on top).
        if (x.Depth != y.Depth)
        {
            return x.Depth > y.Depth ? -1 : 1;
        }

        if (x.Height != y.Height)
        {
            return x.Height > y.Height ? -1 : 1;
        }

        return 0;
    }
}
