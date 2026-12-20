using Tooling;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Rendering.Memory;

namespace RenderingEngine.Rendering.Sprites;

/// <summary>AI Assisted: measures the depth of sprites and orders them for drawing</summary>
internal sealed class SpriteDepthSorter
{
    private readonly int _width;
    private readonly SpriteFrameBuffer _frames;
    private SpriteDepthKey[] _depthKeys = new SpriteDepthKey[32];

    public SpriteDepthSorter(int width, SpriteFrameBuffer frames)
    {
        _width = width;
        _frames = frames;
    }

    public void AssignDistance(scoped ReadOnlySpan<RenderableSprite> sprites)
    {
        int width = this._width;
        float cameraWidthIncr = 2.0f / width;

        for (int j = 0; j < sprites.Length; j++)
        {
            RenderableSprite sprite = sprites[j];
            ref SpriteFrame frame = ref _frames.For(sprite);

            if (sprite is RenderableBasicSprite basicSprite)
            {
                frame.DistanceMin = CalculateDistance(in frame);
                frame.DistanceMax = frame.DistanceMin;
            }
            else if (sprite is RenderableWallSprite wallSprite)
            {
                (frame.DistanceMin, frame.DistanceMax) = CalculateDistanceForWallSprite(in frame);
            }
            else if (sprite is RenderableFloorSprite floorSprite)
            {
                (frame.DistanceMin, frame.DistanceMax) = CalculateDistanceForFloorSprite(in _frames.Outline(floorSprite));
            }
        }

        return;

        float CalculateDistance(in SpriteFrame frame)
        {
            (float textureWidth, _) = frame.Texture.GetScaledDimensions();

            float ry = frame.Rotated.Y;

            float d2x = textureWidth;
            float t1 = -ry * d2x;

            return t1 / -textureWidth;
        }

        (float DistanceMin, float DistanceMax) CalculateDistanceForWallSprite(in SpriteFrame frame)
        {
            float fromToYDistA = CalculateDistance2(frame.R1, frame.R2, frame.XLeft);
            float fromToYDistB = CalculateDistance2(frame.R1, frame.R2, frame.XRight);

            float distanceMin = MathF.Min(fromToYDistA, fromToYDistB);
            float distanceMax = MathF.Max(fromToYDistA, fromToYDistB);

            return (distanceMin, distanceMax);
        }

        static (float DistanceMin, float DistanceMax) CalculateDistanceForFloorSprite(in FloorOutline outline)
        {
            float distanceMin = float.MaxValue;
            float distanceMax = float.MinValue;

            for (int i = 0; i < outline.PointCount; i++)
            {
                float depth = outline.ClippedPoints[i].Y;
                distanceMin = MathF.Min(distanceMin, depth);
                distanceMax = MathF.Max(distanceMax, depth);
            }

            return (distanceMin, distanceMax);
        }

        float CalculateDistance2(Vector2 r1, Vector2 r2, int x)
        {
            float rx1 = r1.X;
            float ry1 = r1.Y;
            float d2x = r2.X - rx1;
            float d2y = r2.Y - ry1;
            float t1 = MathF.FusedMultiplyAdd(rx1, d2y, -ry1 * d2x);

            float cameraRay = -EngineConstants.CameraPlaneX;
            cameraRay += cameraWidthIncr * x;

            return t1 / MathF.FusedMultiplyAdd(cameraRay, d2y, -d2x);
        }
    }

    // AI Assisted: far to near, then by height, read from the frames once per sprite
    public void SortByDepth(Span<RenderableSprite> sprites)
    {
        if (_depthKeys.Length < sprites.Length)
        {
            Array.Resize(ref _depthKeys, sprites.Length);
        }

        Span<SpriteDepthKey> keys = _depthKeys.AsSpan(0, sprites.Length);

        for (int i = 0; i < sprites.Length; i++)
        {
            ref SpriteFrame frame = ref _frames.For(sprites[i]);
            keys[i] = new SpriteDepthKey(frame.Rotated.Y, frame.SortHeight, sprites[i]);
        }

        ArraySortHelper.Sort(keys, SpriteComparer.Instance);

        for (int i = 0; i < sprites.Length; i++)
        {
            sprites[i] = keys[i].Sprite;
        }
    }
}
