
using SoftwareRendererModels;

namespace RenderingEngine.Engine
{
    internal sealed class SpriteComparer : IComparer<RenderableSprite>
    {
        private SpriteComparer() { }

        public readonly static SpriteComparer Instance = new();

        public int Compare(RenderableSprite? x, RenderableSprite? y)
        {
            ArgumentNullException.ThrowIfNull(x);
            ArgumentNullException.ThrowIfNull(y);

            // AI Assisted: far to near by depth of the centre, like Build. At equal depth the sprite
            // whose height is closest to the eye is drawn last (on top).
            float xDepth = x.Rotated.Y;
            float yDepth = y.Rotated.Y;

            if (xDepth != yDepth)
            {
                return xDepth > yDepth ? -1 : 1;
            }

            if (x.SortHeight != y.SortHeight)
            {
                return x.SortHeight > y.SortHeight ? -1 : 1;
            }

            return 0;
        }
    }
}
