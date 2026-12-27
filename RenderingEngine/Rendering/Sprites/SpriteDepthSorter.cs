using Tooling;
using SoftwareRendererModels.Map;
using RenderingEngine.Rendering.Memory;

namespace RenderingEngine.Rendering.Sprites;

/// <summary>
/// Orders sprites for drawing: by depth, then corrected for the pairs that share screen columns
/// and are known from their planes to cover each other the other way round. The other pairs that
/// share columns are ordered by their depth where they overlap, or else by their centres.
/// Pairs that cannot meet on screen or are never drawn in the same layer are not constrained.
/// AI Assisted
/// </summary>
internal sealed class SpriteDepthSorter
{
    private readonly SpriteFrameBuffer _frames;
    private SpriteOrderKey[] _keys = new SpriteOrderKey[32];

    private readonly SpriteConstraintGraph _graph = new();
    private int[] _order = new int[32];

    public SpriteDepthSorter(SpriteFrameBuffer frames)
    {
        _frames = frames;
    }

    public void Sort(scoped Span<SpriteInstance> sprites)
    {
        Span<SpriteOrderKey> keys = Array.EnsureCapacityUnclearedSpan(ref _keys, sprites.Length);

        for (int i = 0; i < sprites.Length; i++)
        {
            SpriteInstance sprite = sprites[i];
            ref readonly SpriteFrame frame = ref _frames.For(sprite);

            keys[i] = CreateKey(sprite, in frame);
        }

        Order(keys, sprites);
    }

    public static SpriteOrderKey CreateKey(SpriteInstance sprite, in SpriteFrame frame) => new()
    {
        Sprite = sprite,
        Id = frame.Sprite.Id,
        IsFlat = frame.Sprite is MapFloorSprite,
        Depth = frame.Rotated.Y,
        Bottom = frame.Bottom,
        Top = frame.Top,
        A = frame.R1,
        B = frame.R2,
        XLeft = frame.XLeft,
        XRight = frame.XRight,
        NearLayer = frame.NearLayer,
        FarLayer = frame.FarLayer
    };

    /// <summary>writes the sprites of <paramref name="keys"/> to <paramref name="sprites"/> in drawing order. Reorders the keys.</summary>
    public void Order(scoped Span<SpriteOrderKey> keys, Span<SpriteInstance> sprites)
    {
        ArraySortHelper.Sort(keys, SpriteComparer.Instance);

        if (!AddConstraints(keys))
        {
            for (int i = 0; i < keys.Length; i++)
            {
                sprites[i] = keys[i].Sprite;
            }

            return;
        }

        Span<int> order = Array.EnsureCapacityUnclearedSpan(ref _order, keys.Length);
        _graph.Emit(order);

        for (int i = 0; i < order.Length; i++)
        {
            sprites[i] = keys[order[i]].Sprite;
        }
    }

    // returns whether any pair has to be drawn against the depth order
    private bool AddConstraints(scoped ReadOnlySpan<SpriteOrderKey> keys)
    {
        _graph.Reset(keys.Length);

        bool reorders = false;

        for (int i = 0; i < keys.Length; i++)
        {
            ref readonly SpriteOrderKey far = ref keys[i];

            for (int j = i + 1; j < keys.Length; j++)
            {
                ref readonly SpriteOrderKey near = ref keys[j];

                if (far.XRight < near.XLeft || near.XRight < far.XLeft || !ShareALayer(in far, in near) ||
                    OnOppositeSidesOfTheHorizon(in far, in near))
                {
                    continue;
                }

                int order = SpriteOcclusion.Order(in far, in near);

                bool isHard = order != 0;

                if (!isHard)
                {
                    order = SpriteOcclusion.OrderByDepth(in far, in near);
                }

                if (order > 0)
                {
                    _graph.Add(j, i, isHard);
                    reorders = true;
                }
                else
                {
                    _graph.Add(i, j, isHard);
                }
            }
        }

        return reorders;
    }

    // the layers are drawn one after the other, so only sprites of the same layer need an order between them
    private static bool ShareALayer(in SpriteOrderKey a, in SpriteOrderKey b) =>
        a.NearLayer <= b.FarLayer && b.NearLayer <= a.FarLayer;

    // what is above the eye and what is below it never meet on screen, wherever the horizon is
    public static bool OnOppositeSidesOfTheHorizon(in SpriteOrderKey a, in SpriteOrderKey b) =>
        (a.Top <= 0f && b.Bottom >= 0f) || (b.Top <= 0f && a.Bottom >= 0f);
}
