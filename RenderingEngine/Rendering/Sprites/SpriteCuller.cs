using SoftwareRendererModels.RenderState;
using RenderingEngine.Rendering.Memory;

namespace RenderingEngine.Rendering.Sprites;

/// <summary>
/// Removes the sprites that cannot be seen.
/// AI Assisted.
/// </summary>
internal sealed class SpriteCuller
{
    private readonly int _width;
    private readonly int _height;
    private readonly SpriteFrameBuffer _frames;

    private readonly List<RenderableSprite> _sprites = [];

    public SpriteCuller(int width, int height, SpriteFrameBuffer frames)
    {
        _width = width;
        _height = height;
        _frames = frames;
    }

    public List<RenderableSprite> FilterOutSpritesOutsideDepth(
        scoped ReadOnlySpan<RenderableSprite> rotatedSprites,
        IReadOnlySet<int> sectors,
        Span<float> maxDepth, Span<float> minDepth)
    {
        _sprites.Clear();

        for (int i = 0; i < rotatedSprites.Length; i++)
        {
            RenderableSprite sprite = rotatedSprites[i];
            
            if (WithinDepth(sprite, maxDepth, minDepth))
            {
                _sprites.Add(sprite);
            }
        }

        return _sprites;


        bool WithinDepth(RenderableSprite sprite, Span<float> maxDepth, Span<float> minDepth)
        {
            ref SpriteFrame frame = ref _frames.For(sprite);
            float distanceMin = frame.DistanceMin;
            float distanceMax = frame.DistanceMax;

            if (!minDepth.IsEmpty)
            {
                for (int x = frame.XLeft; x <= frame.XRight; x++)
                {
                    float minDepthX = minDepth[x];
                    float maxDepthX = maxDepth[x];

                    if (minDepthX >= maxDepthX)
                        continue;

                    if (SharedHelpers.WithinInclusive(distanceMin, minDepthX, maxDepthX) ||
                        SharedHelpers.WithinInclusive(distanceMax, minDepthX, maxDepthX) ||
                        SharedHelpers.WithinInclusive(minDepthX, distanceMin, distanceMax) ||
                        SharedHelpers.WithinInclusive(maxDepthX, distanceMin, distanceMax))
                    {
                        return sectors.Contains(sprite.SectorId);
                    }
                }

                return false;
            }

            for (int x = frame.XLeft; x <= frame.XRight; x++)
            {
                if (maxDepth[x] >= distanceMin || maxDepth[x] >= distanceMax)
                {
                    return sectors.Contains(sprite.SectorId);
                }
            }

            return false;
        }
    }

    public Span<RenderableSprite> FilterOutSpritesBehindPlayer(Span<RenderableSprite> rotatedSprites)
    {
        // in-place sort out sprites and trim the span

        int j = 0;

        for (int i = 0; i < rotatedSprites.Length; i++)
        {
            RenderableSprite sprite = rotatedSprites[i];
            ref SpriteFrame frame = ref _frames.For(sprite);

            (float x1, float y1) = frame.R1;
            (float x2, float y2) = frame.R2;

            // Similar to Walls
            // 1. We cull sprites that are behind the player
            // 2. We cull sprites where all points are outside the view cone
            // 3. We performn backface culling where appropriate

            if (sprite is RenderableFloorSprite)
            {
                (float x3, float y3) = frame.R3;
                (float x4, float y4) = frame.R4;

                if (y1 <= 0f && y2 <= 0f && y3 <= 0f && y4 <= 0f)
                {
                    continue;
                }

                if ((x1 < -y1 && x2 < -y2 && x3 < -y3 && x4 < -y4) || (x1 > y1 && x2 > y2 && x3 > y3 && x4 > y4))
                {
                    continue;
                }

            }
            else
            {
                if (y1 <= 0f && y2 <= 0f)
                {
                    continue;
                }

                if ((x1 < -y1 && x2 < -y2) || (x1 > y1 && x2 > y2))
                {
                    continue;
                }

                if ((sprite is RenderableWallSprite wallSprite) && wallSprite.TwoSided == false &&
                    (frame.Flipped ? (x2 * y1 < y2 * x1) : (x2 * y1 > y2 * x1)))
                {
                    continue;
                }

            }

            rotatedSprites[j] = sprite;
            j++;
        }

        return rotatedSprites[..j];
    }

    public static Span<RenderableSprite> FilterOutSpritesWithoutSector(Span<RenderableSprite> rotatedSprites)
    {
        int j = 0;

        for (int i = 0; i < rotatedSprites.Length; i++)
        {
            RenderableSprite sprite = rotatedSprites[i];

            if (sprite.SectorId == -1)
            {
                continue;
            }

            rotatedSprites[j] = sprite;
            j++;
        }

        return rotatedSprites[..j];
    }

    public Span<RenderableSprite> FilterOutNonIntersectingSprites(Span<RenderableSprite> rotatedSprites)
    {
        // in-place sort out sprites and trim the span

        int j = 0;

        for (int i = 0; i < rotatedSprites.Length; i++)
        {
            RenderableSprite sprite = rotatedSprites[i];
            ref SpriteFrame frame = ref _frames.For(sprite);

            if (!IntersectsView(in frame))
            {
                continue;
            }

            if (sprite is RenderableWallSprite or RenderableBasicSprite)
            {
                if (frame.YLeftCeil == frame.YLeftFloor || frame.YRightCeil == frame.YRightFloor)
                {
                    continue;
                }

                if (frame.YLeftFloor < 0 && frame.YRightFloor < 0)
                {
                    continue;
                }

                if (frame.YLeftCeil > this._height && frame.YRightCeil > this._height)
                {
                    continue;
                }
            }

            rotatedSprites[j] = sprite;
            j++;
        }

        return rotatedSprites[..j];

        bool IntersectsView(in SpriteFrame frame)
        {
            if (!frame.IntersectsView)
            {
                return false;
            }

            return ((0 <= frame.XLeft) && (frame.XLeft <= this._width)) || ((0 <= frame.XRight) && (frame.XRight <= this._width));
        }
    }
}
