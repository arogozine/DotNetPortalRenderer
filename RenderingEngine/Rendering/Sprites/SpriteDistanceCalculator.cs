using SoftwareRendererModels.RenderState;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Walls;

namespace RenderingEngine.Rendering.Sprites;

/// <summary>
/// Measures the nearest and farthest depth of sprites, used to cull and to draw them.
/// AI Assisted.
/// </summary>
internal sealed class SpriteDistanceCalculator
{
    private readonly int _width;
    private readonly SpriteFrameBuffer _frames;

    public SpriteDistanceCalculator(int width, SpriteFrameBuffer frames)
    {
        _width = width;
        _frames = frames;
    }

    public void AssignDistance(scoped ReadOnlySpan<RenderableSprite> sprites)
    {
        int width = this._width;
        float cameraWidthIncr = 2.0f / width * EngineConstants.CameraPlaneX;

        for (int j = 0; j < sprites.Length; j++)
        {
            RenderableSprite sprite = sprites[j];
            ref SpriteFrame frame = ref _frames.For(sprite);

            if (sprite is RenderableBasicSprite)
            {
                frame.DistanceMin = CalculateDistance(in frame);
                frame.DistanceMax = frame.DistanceMin;
            }
            else if (sprite is RenderableWallSprite)
            {
                (frame.DistanceMin, frame.DistanceMax) = CalculateDistanceForWallSprite(in frame, cameraWidthIncr);
            }
            else if (sprite is RenderableFloorSprite floorSprite)
            {
                (frame.DistanceMin, frame.DistanceMax) = CalculateDistanceForFloorSprite(in _frames.Outline(floorSprite));
            }
        }
    }

    private static float CalculateDistance(in SpriteFrame frame)
    {
        (float textureWidth, _) = frame.Texture.GetScaledDimensions();

        float ry = frame.Rotated.Y;

        float d2x = textureWidth;
        float t1 = -ry * d2x;

        return t1 / -textureWidth;
    }

    private static (float DistanceMin, float DistanceMax) CalculateDistanceForWallSprite(in SpriteFrame frame, float cameraWidthIncr)
    {
        float rx1 = frame.R1.X;
        float ry1 = frame.R1.Y;
        float d2x = frame.R2.X - rx1;
        float d2y = frame.R2.Y - ry1;
        float t1 = MathF.FusedMultiplyAdd(rx1, d2y, -ry1 * d2x);

        float fromToYDistA = WallProjection.CalculateDistance2(CameraRay(frame.XLeft, cameraWidthIncr), t1, d2y, d2x);
        float fromToYDistB = WallProjection.CalculateDistance2(CameraRay(frame.XRight, cameraWidthIncr), t1, d2y, d2x);

        float distanceMin = MathF.Min(fromToYDistA, fromToYDistB);
        float distanceMax = MathF.Max(fromToYDistA, fromToYDistB);

        return (distanceMin, distanceMax);

        static float CameraRay(int x, float cameraWidthIncr)
        {
            return -EngineConstants.CameraPlaneX + cameraWidthIncr * x;
        }
    }

    private static (float DistanceMin, float DistanceMax) CalculateDistanceForFloorSprite(in FloorOutline outline)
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
}
