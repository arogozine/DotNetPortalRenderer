using Tooling;
using SoftwareRendererModels.RenderState;
using RenderingEngine.Rendering.Memory;

namespace RenderingEngine.Rendering.Sprites;

/// <summary>
/// Orders sprites for drawing: by depth, then corrected for the pairs that share screen columns
/// and are known from their planes to cover each other the other way round. The other pairs that
/// share columns are ordered by their depth where they overlap, or else by their centres.
/// Pairs that cannot meet on screen are not constrained.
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

    public void Sort(Span<RenderableSprite> sprites)
    {
        if (_keys.Length < sprites.Length)
        {
            Array.Resize(ref _keys, sprites.Length);
        }

        Span<SpriteOrderKey> keys = _keys.AsSpan(0, sprites.Length);

        for (int i = 0; i < sprites.Length; i++)
        {
            RenderableSprite sprite = sprites[i];
            ref SpriteFrame frame = ref _frames.For(sprite);

            keys[i] = CreateKey(sprite, in frame);
        }

        Order(keys, sprites);
    }

    public static SpriteOrderKey CreateKey(RenderableSprite sprite, in SpriteFrame frame) => new()
    {
        Sprite = sprite,
        Id = sprite.Id,
        IsFlat = sprite is RenderableFloorSprite,
        Depth = frame.Rotated.Y,
        Bottom = frame.SortBottom,
        Top = frame.SortTop,
        A = frame.R1,
        B = frame.R2,
        XLeft = frame.XLeft,
        XRight = frame.XRight
    };

    /// <summary>writes the sprites of <paramref name="keys"/> to <paramref name="sprites"/> in drawing order. Reorders the keys.</summary>
    public void Order(Span<SpriteOrderKey> keys, Span<RenderableSprite> sprites)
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

        if (_order.Length < keys.Length)
        {
            Array.Resize(ref _order, keys.Length);
        }

        Span<int> order = _order.AsSpan(0, keys.Length);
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

                if (far.XRight < near.XLeft || near.XRight < far.XLeft || OnOppositeSidesOfTheHorizon(in far, in near))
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

    // what is above the eye and what is below it never meet on screen, wherever the horizon is
    public static bool OnOppositeSidesOfTheHorizon(in SpriteOrderKey a, in SpriteOrderKey b) =>
        (a.Top <= 0f && b.Bottom >= 0f) || (b.Top <= 0f && a.Bottom >= 0f);
}
