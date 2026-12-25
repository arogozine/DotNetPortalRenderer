using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Geometry;
using RenderingEngine.Rendering.Walls;

namespace RenderingEngine.Rendering.Sprites;

/// <summary>
/// Projects a sprite in camera space onto the screen.
/// AI Assisted
/// </summary>
internal sealed class SpriteProjection
{
    private const float EdgeOnEpsilon = 1e-3f;
    private const float MinDepth = 1e-6f;
    private const float RowRounding = 1f / 256f;

    private readonly int _width;
    private readonly int _height;
    private readonly AssetStore _assets;

    public SpriteProjection(int width, int height, AssetStore assets)
    {
        _width = width;
        _height = height;
        _assets = assets;
    }

    // clips an upright sprite to the view and projects it
    public void CalculateSpritePlane(RenderableSprite sprite, ref SpriteFrame frame, float yFloor, float yaw)
    {
        // wall and face sprites differ only in how the mirroring is tracked
        bool isWall = sprite is RenderableWallSprite;
        GameTextureInfo textureInfo = frame.Texture;
        GameTexture texture = _assets.GetTexture(textureInfo);
        float textureHeight = texture.Height * (textureInfo.YScale ?? 1f);

        frame.Bottom = yFloor;
        frame.Top = yFloor + textureHeight;

        // the reflected ends of a mirrored wall sprite already mirror its image, the flip for that is only for culling
        if (isWall)
        {
            frame.Flipped = frame.ViewFlipped;
        }

        (float rx1, float ry1) = frame.R1;
        (float rx2, float ry2) = frame.R2;

        float yCeil, yLeftCeil, yLeftFloor, yRightCeil, yRightFloor;
        float scale = _width * -EngineConstants.HeightToWidthRatio;
        float halfWidth = _width / 2f;
        float halfHeight = _height / 2f;

        float xLeft = halfWidth - rx1 / ry1 * scale;
        float xRight = halfWidth - rx2 / ry2 * scale;

        // order left to right
        if (xLeft > xRight)
        {
            (xLeft, xRight) = (xRight, xLeft);

            (rx1, rx2) = (rx2, rx1);
            (ry1, ry2) = (ry2, ry1);

            (frame.R1, frame.R2) = (frame.R2, frame.R1);

            if (isWall)
            {
                frame.Flipped = true;
            }
        }

        // an end of the sprite is behind the eye
        if (ry1 <= 0f || ry2 <= 0f)
        {
            float d2x = rx2 - rx1;
            float d2y = ry2 - ry1;

            bool intersectsL = SlopeMath.TryGetSegmentIntersectionZero2(-EngineConstants.CameraPlaneX, rx1, ry1, d2x, d2y,
                out float xDistanceL, out float yDistanceL);

            bool intersectsR = SlopeMath.TryGetSegmentIntersectionZero2(EngineConstants.CameraPlaneX, rx2, ry2, -d2x, -d2y,
                out float xDistanceR, out float yDistanceR);

            if (intersectsL && intersectsR)
            {
                rx1 = xDistanceL;
                ry1 = yDistanceL;

                rx2 = xDistanceR;
                ry2 = yDistanceR;

                xLeft = 0;
                xRight = _width - 1;

                frame.IntersectsView = true;

                if (!isWall)
                {
                    frame.Flipped = !frame.Flipped;
                }
            }
            else if (intersectsL || intersectsR)
            {
                float xDistance = intersectsL ? xDistanceL : xDistanceR;
                float yDistance = intersectsL ? yDistanceL : yDistanceR;

                if (ry1 <= 0f)
                {
                    rx1 = xDistance;
                    ry1 = yDistance;
                    xLeft = halfWidth - rx1 / ry1 * scale;
                }
                else
                {
                    rx2 = xDistance;
                    ry2 = yDistance;
                    xRight = halfWidth - rx2 / ry2 * scale;
                }

                if (!isWall)
                {
                    frame.Flipped = !frame.Flipped;
                }
            }
            else
            {
                // an end is behind the eye and the sprite crosses neither side of the view, so none of it is in view
                frame.IntersectsView = false;
                return;
            }
        }

        if (xLeft == xRight)
        {
            frame.IntersectsView = false;
            return;
        }

        Clamp(ref xLeft, ref xRight);

        if (isWall)
        {
            frame.Flipped = frame.Flipped ? rx2 * ry1 < ry2 * rx1 : rx2 * ry1 > ry2 * rx1;
        }

        // order left to right
        if (xLeft > xRight)
        {
            (xLeft, xRight) = (xRight, xLeft);

            (rx1, rx2) = (rx2, rx1);
            (ry1, ry2) = (ry2, ry1);

            (frame.R1, frame.R2) = (frame.R2, frame.R1);

            if (!isWall)
            {
                frame.Flipped = !frame.Flipped;
            }
        }

        frame.IntersectsView |= WallProjection.CalculatePlaneIntersectionsForWall(_width, xLeft, xRight, ref rx1, ref ry1, ref rx2, ref ry2);

        if (frame.IntersectsView)
        {
            yCeil = yFloor + textureHeight;
            yLeftCeil = halfHeight - (yCeil / ry1 - yaw) * _height;
            yLeftFloor = halfHeight - (yFloor / ry1 - yaw) * _height;
            yRightCeil = halfHeight - (yCeil / ry2 - yaw) * _height;
            yRightFloor = halfHeight - (yFloor / ry2 - yaw) * _height;

            frame.XLeft = float.ConvertToIntegerNative<int>(xLeft);
            frame.XRight = float.ConvertToIntegerNative<int>(xRight);
            frame.YLeftCeil = float.ConvertToIntegerNative<int>(yLeftCeil);
            frame.YLeftFloor = float.ConvertToIntegerNative<int>(yLeftFloor);
            frame.YRightCeil = float.ConvertToIntegerNative<int>(yRightCeil);
            frame.YRightFloor = float.ConvertToIntegerNative<int>(yRightFloor);
        }

        return;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void Clamp(ref float xLeft, ref float xRight)
        {
            xLeft = Math.Clamp(xLeft, 0f, _width - 1f);
            xRight = Math.Clamp(xRight, 0f, _width - 1f);
        }
    }

    // clips the floor quad to the view frustum in camera space, then projects the clipped polygon.
    public void CalculateFloorPlane(RenderableFloorSprite sprite, ref SpriteFrame frame, ref FloorOutline outline, float yFloor, float yaw)
    {
        frame.IntersectsView = false;
        frame.Bottom = yFloor;
        frame.Top = yFloor;
        outline.PointCount = 0;

        if (MathF.Abs(yFloor) < EdgeOnEpsilon)
        {
            return;
        }

        // yFloor > 0: the sprite is above the eye, so only its underside can be seen
        if (sprite.OneSided && (yFloor > 0f) != sprite.VisibleFromBelow)
        {
            return;
        }

        Span<Vector2> source = stackalloc Vector2[FloorOutline.MaxPoints];
        Span<Vector2> target = stackalloc Vector2[FloorOutline.MaxPoints];

        // ring order of the rectangle: A, B, D, C
        source[0] = frame.R1;
        source[1] = frame.R2;
        source[2] = frame.R4;
        source[3] = frame.R3;

        int count = 4;

        // planes are (a * x + b * depth + c >= 0): left, right, top of the screen, bottom of the screen
        count = ClipPolygon(source, count, target, 1f, 1f, 0f);
        count = ClipPolygon(target, count, source, -1f, 1f, 0f);
        count = ClipPolygon(source, count, target, 0f, 0.5f + yaw, -yFloor);
        count = ClipPolygon(target, count, source, 0f, 0.5f - yaw, yFloor);

        if (count < 3)
        {
            return;
        }

        float scale = _width * -EngineConstants.HeightToWidthRatio;
        float halfWidth = _width / 2f;
        float halfHeight = _height / 2f;
        float maxX = _width - 1f;
        float maxY = _height;

        float minScreenX = float.MaxValue;
        float maxScreenX = float.MinValue;
        float minDepth = float.MaxValue;
        float maxDepth = float.MinValue;

        for (int i = 0; i < count; i++)
        {
            Vector2 p = source[i];
            float depth = MathF.Max(p.Y, MinDepth);

            float screenX = Math.Clamp(halfWidth - p.X / depth * scale, 0f, maxX);
            float screenY = Math.Clamp(halfHeight - (yFloor / depth - yaw) * _height, 0f, maxY);

            // rows are truncated, so an edge rounded to just above the bottom of the screen would lose the last row
            if (screenY > maxY - RowRounding)
            {
                screenY = maxY;
            }

            outline.ClippedPoints[i] = p;
            outline.ScreenPoints[i] = new Vector2(screenX, screenY);

            minScreenX = MathF.Min(minScreenX, screenX);
            maxScreenX = MathF.Max(maxScreenX, screenX);
            minDepth = MathF.Min(minDepth, p.Y);
            maxDepth = MathF.Max(maxDepth, p.Y);
        }

        int xLeft = float.ConvertToIntegerNative<int>(MathF.Ceiling(minScreenX));
        int xRight = float.ConvertToIntegerNative<int>(MathF.Floor(maxScreenX));

        // narrower than a column
        if (xLeft > xRight)
        {
            return;
        }

        outline.PointCount = count;
        frame.DistanceMin = minDepth;
        frame.DistanceMax = maxDepth;
        frame.XLeft = xLeft;
        frame.XRight = xRight;
        frame.IntersectsView = true;

        return;

        static int ClipPolygon(ReadOnlySpan<Vector2> from, int fromCount, Span<Vector2> to, float a, float b, float c)
        {
            if (fromCount < 3)
            {
                return 0;
            }

            int n = 0;
            Vector2 previous = from[fromCount - 1];
            float previousSide = a * previous.X + b * previous.Y + c;

            for (int i = 0; i < fromCount; i++)
            {
                Vector2 current = from[i];
                float currentSide = a * current.X + b * current.Y + c;

                if ((previousSide >= 0f) != (currentSide >= 0f))
                {
                    to[n++] = Vector2.Lerp(previous, current, previousSide / (previousSide - currentSide));
                }

                if (currentSide >= 0f)
                {
                    to[n++] = current;
                }

                previous = current;
                previousSide = currentSide;
            }

            return n;
        }
    }
}
