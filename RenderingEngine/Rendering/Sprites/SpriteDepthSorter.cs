using Tooling;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Rendering.Memory;

namespace RenderingEngine.Rendering.Sprites;

/// <summary>
/// Orders sprites for drawing: by depth, then corrected for the pairs that share screen columns
/// and are known from their planes to cover each other the other way round.
/// AI Assisted
/// </summary>
internal sealed class SpriteDepthSorter
{
    private readonly SpriteFrameBuffer _frames;
    private SpriteOrderKey[] _keys = new SpriteOrderKey[32];

    // bit matrix: bit j of row i is set when i is drawn before j
    private ulong[] _drawnBefore = [];
    private int[] _waitingFor = [];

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

            keys[i] = new SpriteOrderKey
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
        }

        Order(keys, sprites);
    }

    /// <summary>writes the sprites of <paramref name="keys"/> to <paramref name="sprites"/> in drawing order. Reorders the keys.</summary>
    public void Order(Span<SpriteOrderKey> keys, Span<RenderableSprite> sprites)
    {
        ArraySortHelper.Sort(keys, SpriteComparer.Instance);

        int count = keys.Length;
        int stride = (count + 63) >> 6;

        if (!AddConstraints(keys, stride))
        {
            for (int i = 0; i < count; i++)
            {
                sprites[i] = keys[i].Sprite;
            }

            return;
        }

        EmitInConstraintOrder(keys, sprites, stride);
    }

    // returns whether any pair has to be drawn against the depth order
    private bool AddConstraints(scoped ReadOnlySpan<SpriteOrderKey> keys, int stride)
    {
        int count = keys.Length;

        if (_waitingFor.Length < count)
        {
            Array.Resize(ref _waitingFor, count);
        }

        if (_drawnBefore.Length < count * stride)
        {
            Array.Resize(ref _drawnBefore, count * stride);
        }

        _waitingFor.AsSpan(0, count).Clear();
        _drawnBefore.AsSpan(0, count * stride).Clear();

        bool reorders = false;

        for (int i = 0; i < count; i++)
        {
            ref readonly SpriteOrderKey far = ref keys[i];

            for (int j = i + 1; j < count; j++)
            {
                ref readonly SpriteOrderKey near = ref keys[j];

                if (far.XRight < near.XLeft || near.XRight < far.XLeft)
                {
                    continue;
                }

                int order = SpriteOcclusion.Order(in far, in near);

                if (order < 0)
                {
                    AddConstraint(i, j);
                }
                else if (order > 0)
                {
                    AddConstraint(j, i);
                    reorders = true;
                }
            }
        }

        return reorders;

        void AddConstraint(int first, int second)
        {
            _drawnBefore[first * stride + (second >> 6)] |= 1UL << second;
            _waitingFor[second]++;
        }
    }

    // takes the farthest sprite that waits for no other. In a cycle there is none, and the farthest one left is taken.
    private void EmitInConstraintOrder(
        scoped ReadOnlySpan<SpriteOrderKey> keys,
        scoped Span<RenderableSprite> sprites,
        int stride)
    {
        const int Emitted = -1;

        Span<int> waitingFor = _waitingFor.AsSpan(0, keys.Length);
        int first = 0;

        for (int slot = 0; slot < keys.Length; slot++)
        {
            while (waitingFor[first] == Emitted)
            {
                first++;
            }

            int next = first;

            for (int i = first; i < waitingFor.Length; i++)
            {
                if (waitingFor[i] == 0)
                {
                    next = i;
                    break;
                }
            }

            sprites[slot] = keys[next].Sprite;
            waitingFor[next] = Emitted;

            ReadOnlySpan<ulong> row = _drawnBefore.AsSpan(next * stride, stride);

            for (int word = 0; word < row.Length; word++)
            {
                for (ulong bits = row[word]; bits != 0; bits &= bits - 1)
                {
                    int after = (word << 6) + BitOperations.TrailingZeroCount(bits);

                    // already emitted if it was taken to break a cycle
                    if (waitingFor[after] > 0)
                    {
                        waitingFor[after]--;
                    }
                }
            }
        }
    }
}
