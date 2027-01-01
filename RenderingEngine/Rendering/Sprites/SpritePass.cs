using RenderingEngine.Rendering.Textures;
using Tooling;
using SoftwareRendererModels.Assets;
using SoftwareRendererModels.Map;
using System.Numerics;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Pixels;
using RenderingEngine.Rendering.Walls;

namespace RenderingEngine.Rendering.Sprites;

// AI Assisted
// draws sprites and transparent walls, and keeps the render window of each portal layer to clip them with
internal sealed unsafe class SpritePass
{
    private readonly int _pixelWidth;
    private readonly int _pixelHeight;
    private readonly ColumnRange _strip;
    private readonly void* _buffer;
    private readonly float* _rowDistances;
    private readonly DynamicAlignedMemoryPool _spriteCache;
    private readonly SpriteFrameBuffer _spriteFrames;
    private readonly TextureStore _textures;
    private readonly ColumnWindow _window;
    private readonly WallRows _rows;
    private readonly TexelColumns _texels;
    private readonly GameRules _rules;
    private readonly SpriteClipper _clipper;

    public SpritePass(FrameResources resources, GameRules rules, SpriteClipper clipper)
    {
        _pixelWidth = resources.PixelWidth;
        _pixelHeight = resources.PixelHeight;
        _strip = resources.Strip;
        _buffer = resources.Buffer;
        _rowDistances = resources.RowDistances;
        _spriteCache = resources.SpriteCacheMemoryPool;
        _spriteFrames = resources.SpriteFrames;
        _textures = resources.Textures;
        _rules = rules;
        _clipper = clipper;
        _window = resources.Columns.Window;
        _rows = resources.Columns.Rows;
        _texels = resources.Columns.Texels;
    }

    // the first layer is only clipped to the strip
    public void BeginFrame()
    {
        LayerWindow window = _spriteCache.LayerWindow(0, _pixelWidth);

        window.Top.Clear();
        window.Bottom.Clear();
        window.Bottom[_strip.From.._strip.To].Fill(_pixelHeight);
    }

    public void CacheWindowsForSpriteRendering(int depth)
    {
        int offset = depth * _pixelWidth;

        ResizeCacheIfNeeded();

        LayerWindow window = _spriteCache.LayerWindow(depth + 1, _pixelWidth);

        _rows.Top.CopyTo(window.Top);
        _rows.Bottom.CopyTo(window.Bottom);

        Clamp(window.Top, window.Bottom);

        return;

        void ResizeCacheIfNeeded()
        {
            int minSize = offset + _pixelWidth << 1;

            if (_spriteCache.GetBucketSize<int>() <= minSize)
            {
                _spriteCache.ReAlloc(minSize);
            }
        }

        void Clamp(scoped Span<int> windowTop, Span<int> windowBottom)
        {
            int* ceilingStartPtr = _window.CeilingStartPtr;
            int* floorEndPtr = _window.FloorEndPtr;

            int start = 0;
            int length = _pixelWidth;

            if (Vector.IsHardwareAccelerated && length > 128)
            {
                int rem = length % Vector<int>.Count;
                length -= rem;

                Vector<int> zero = Vector<int>.Zero;
                Vector<int> max = Vector.Create(_pixelHeight);
                Vector<int> ceilingStartV, floorEndV;
                Vector<int> windowTopV, windowBottomV;

                for (int i = 0; i < length; i += Vector<int>.Count)
                {
                    ceilingStartV = Vector.LoadAlignedNonTemporal(&ceilingStartPtr[i]);
                    floorEndV = Vector.LoadAlignedNonTemporal(&floorEndPtr[i]);

                    ceilingStartV = Vector.ClampNative(ceilingStartV, zero, max);
                    floorEndV = Vector.ClampNative(floorEndV, zero, max);

                    windowTopV = Vector.LoadUnsafe(ref windowTop[i]);
                    windowTopV = Vector.ClampNative(windowTopV, ceilingStartV, floorEndV);
                    Vector.StoreUnsafe(windowTopV, ref windowTop[i]);

                    windowBottomV = Vector.LoadUnsafe(ref windowBottom[i]);
                    windowBottomV = Vector.ClampNative(windowBottomV, ceilingStartV, floorEndV);
                    Vector.StoreUnsafe(windowBottomV, ref windowBottom[i]);
                }

                start = length;
                length += rem;
            }

            for (int i = start; i < length; i++)
            {
                int ceilingStart = ceilingStartPtr[i];
                int floorEnd = floorEndPtr[i];

                ceilingStart = Math.Clamp(ceilingStart, 0, _pixelHeight);
                floorEnd = Math.Clamp(floorEnd, 0, _pixelHeight);

                windowTop[i] = Math.Clamp(windowTop[i], ceilingStart, floorEnd);
                windowBottom[i] = Math.Clamp(windowBottom[i], ceilingStart, floorEnd);
            }
        }
    }

    public void DrawTransparentWall(
        in FrameContext frame,
        TransparentWall renderableWall,
        ColumnScratch scratch)
    {
        MapWall wall = renderableWall.Wall;
        GameTextureInfo textureInfo = wall.MiddleTexture!;

        TexturedSpans spans = _rules.CalculateTransparentWall(in frame, renderableWall, scratch.RunsPtr);

        short shade = wall.Shade ?? frame.Sectors.StateOf(wall.Sector).WallShade;

        DrawSpriteShared(shade, false, in spans, false, textureInfo, _rules.TransparentWallsTile);
    }

    public void DrawSprite(
        in FrameContext frame,
        SpriteInstance sprite,
        int depth,
        ColumnScratch scratch)
    {
        ref readonly SpriteState state = ref frame.Sprites[sprite.StateIndex];
        short shade = state.Sprite.Shade ?? frame.Sectors.StateOf(frame.Sectors[state.SectorId]).FloorShade;

        switch (state.Sprite)
        {
            case MapWallSprite:
                DrawWallSprite(sprite, shade, depth, scratch);
                break;
            case MapFloorSprite floorSprite:
                DrawFloorSprite(in frame, sprite, floorSprite, shade, depth, scratch);
                break;
            default:
                DrawFaceSprite(sprite, shade, depth, scratch);
                break;
        }
    }

    private unsafe void DrawFaceSprite(SpriteInstance sprite, short shade, int depth, ColumnScratch scratch)
    {
        ReadOnlySpan<int> columnLayers = _clipper.ColumnLayers(sprite);
        ref readonly SpriteFrame spriteFrame = ref _spriteFrames.For(sprite);
        LayerWindow window = _spriteCache.LayerWindow(depth, _pixelWidth);

        GameTextureInfo texture = spriteFrame.Texture;

        int width = _pixelWidth;
        int textureHeight = texture.Height;
        int textureWidth = texture.Width;

        float cameraWidthIncr = 2.0f / width * EngineConstants.CameraPlaneX;

        float rx1 = spriteFrame.R1.X;

        int spriteFromX = spriteFrame.XLeft;
        int spriteToX = spriteFrame.XRight;

        int spriteStartY = spriteFrame.YLeftCeil;
        int spriteEndY = spriteFrame.YLeftFloor;

        float fromToYDist = spriteFrame.Rotated.Y;

        float cameraRay = -1f * EngineConstants.CameraPlaneX + cameraWidthIncr * spriteFromX;

        float textureLen = texture.Width / spriteFrame.Length;

        int spriteStartRow = float.ConvertToIntegerNative<int>(spriteStartY);
        int spriteEndRow = float.ConvertToIntegerNative<int>(spriteEndY);
        int spriteHeight = spriteEndRow - spriteStartRow;
        // a sprite without rows never uses its texture step, as every clamped column range is empty
        int textureYIncr = spriteHeight > 0 ? (textureHeight << 16) / spriteHeight : 0;
        var writer = new SpanWriter(in _texels, scratch.RunsPtr, spriteFromX, spriteToX);

        for (int x = spriteFromX; x <= spriteToX; x++, cameraRay += cameraWidthIncr)
        {
            int ceilingStart = window.Top[x];
            int floorEnd = window.Bottom[x];

            if (columnLayers[x - spriteFromX] != depth || floorEnd <= ceilingStart)
            {
                writer.Skip(x);
                continue;
            }

            int clampedFromY = Math.Clamp(spriteStartRow, ceilingStart, floorEnd);
            int clampedToY = Math.Clamp(spriteEndRow, ceilingStart, floorEnd);

            if (clampedFromY >= clampedToY)
            {
                writer.Skip(x);
                continue;
            }

            float distX = MathF.FusedMultiplyAdd(fromToYDist, cameraRay, -rx1);
            int textureXLocation = float.ConvertToIntegerNative<int>(MathF.Abs(distX) * textureLen);

            if (textureXLocation >= textureWidth)
            {
                writer.Skip(x);
                continue;
            }

            textureXLocation *= textureHeight;

            int textureYPos = (clampedFromY - spriteStartRow) * textureYIncr;

            writer.Set(x, clampedFromY, clampedToY, (uint)textureXLocation,
                float.ConvertToIntegerNative<uint>(textureYPos), float.ConvertToIntegerNative<uint>(textureYIncr));
        }

        TexturedSpans spans = writer.Finish();

        DrawSpriteShared(shade, spriteFrame.Flipped, in spans, true, texture);
    }

    private void DrawWallSprite(SpriteInstance sprite, short shade, int depth, ColumnScratch scratch)
    {
        ReadOnlySpan<int> columnLayers = _clipper.ColumnLayers(sprite);
        ref readonly SpriteFrame spriteFrame = ref _spriteFrames.For(sprite);
        LayerWindow window = _spriteCache.LayerWindow(depth, _pixelWidth);

        GameTextureInfo texture = spriteFrame.Texture;

        int width = _pixelWidth;
        int textureHeight = texture.Height;
        int textureWidth = texture.Width;

        int xLeft = spriteFrame.XLeft;
        int xRight = spriteFrame.XRight;

        int spriteFromX = xLeft;
        int spriteToX = xRight;

        RenderablePlaneInfo yPlaneInfo = WallProjection.CalculateLeftWallYPlaneInfo(in spriteFrame);
        float spriteStartY = yPlaneInfo.WallStartY;
        float ceilDistIncr = yPlaneInfo.CeilDistIncr;
        float spriteEndY = yPlaneInfo.WallEndY;
        float floorDistIncr = yPlaneInfo.FloorDistIncr;

        int xOffset = 0;

        float xScale = texture.Width / spriteFrame.Length;

        (float cameraWidthIncr, float t1, float d2y, float d2x) = WallProjection.CalculateCameraRay(spriteFrame.R1, spriteFrame.R2, width);
        float cameraRay = WallProjection.CameraRayAt(spriteFromX, cameraWidthIncr);

        var writer = new SpanWriter(in _texels, scratch.RunsPtr, spriteFromX, spriteToX);

        for (int x = spriteFromX; x <= spriteToX; x++, cameraRay += cameraWidthIncr, spriteStartY += ceilDistIncr, spriteEndY += floorDistIncr)
        {
            int ceilingStart = window.Top[x];
            int floorEnd = window.Bottom[x];

            if (columnLayers[x - spriteFromX] != depth || floorEnd <= ceilingStart)
            {
                writer.Skip(x);
                continue;
            }

            int spriteStartRow = float.ConvertToIntegerNative<int>(spriteStartY);
            int spriteEndRow = float.ConvertToIntegerNative<int>(spriteEndY);
            int clampedFromY = Math.Clamp(spriteStartRow, ceilingStart, floorEnd);
            int clampedToY = Math.Clamp(spriteEndRow, ceilingStart, floorEnd);

            if (clampedFromY >= clampedToY)
            {
                writer.Skip(x);
                continue;
            }

            float textureXLocation = WallProjection.CalculateDistance(spriteFrame.R1, cameraRay, t1, d2y, d2x);

            textureXLocation = MathF.FusedMultiplyAdd(textureXLocation, xScale, xOffset);

            if (textureXLocation >= textureWidth)
            {
                writer.Skip(x);
                continue;
            }

            int textureYIncr = (textureHeight << 16) / (spriteEndRow - spriteStartRow);
            int textureXPos = float.ConvertToIntegerNative<int>(textureXLocation);
            textureXPos *= textureHeight;

            int textureYPos = (clampedFromY - spriteStartRow) * textureYIncr;

            writer.Set(x, clampedFromY, clampedToY, (uint)textureXPos,
                float.ConvertToIntegerNative<uint>(textureYPos), float.ConvertToIntegerNative<uint>(textureYIncr));
        }

        TexturedSpans spans = writer.Finish();

        DrawSpriteShared(shade, spriteFrame.Flipped, in spans, false, texture);
    }

    private void DrawSpriteShared(
        short shade,
        bool flipped,
        in TexturedSpans spans,
        bool renderHorizontally,
        GameTextureInfo texture,
        bool tiled = false
        )
    {
        uint* screenPtr = (uint*)_buffer;
        bool opaque = Math.Clamp(texture.Alpha, 0f, 1f) == 1f;

        ref readonly uint textureRef = ref _textures.GetBinaryRef<uint>(texture.Texture, texture.Palette, shade,
            SpanDrawer.ColumnTransform(texture.RenderingOptions, flipped));

        fixed (uint* texturePtr = &textureRef)
        {
            if (renderHorizontally)
            {
                if (opaque)
                {
                    SpanDrawer.DrawRows<DrawTransparentPixel>(in spans, texturePtr, screenPtr, _pixelWidth);
                }
                else
                {
                    SpanDrawer.DrawRows<DrawAlphaPixel>(in spans, texturePtr, screenPtr, _pixelWidth);
                }
            }
            else if (opaque)
            {
                SpanDrawer.DrawColumns<DrawTransparentPixel>(in spans, texturePtr, screenPtr, _pixelWidth, texture.Height, tiled);
            }
            else
            {
                SpanDrawer.DrawColumns<DrawAlphaPixel>(in spans, texturePtr, screenPtr, _pixelWidth, texture.Height, tiled);
            }
        }
    }

    private void DrawFloorSprite(
        in FrameContext frame,
        SpriteInstance sprite,
        MapFloorSprite floorSprite,
        short shade,
        int depth,
        ColumnScratch scratch)
    {
        ref readonly SpriteFrame spriteFrame = ref _spriteFrames.For(sprite);
        ref readonly FloorOutline outline = ref _spriteFrames.Outline(sprite);
        (float xScale, float yScale) = spriteFrame.Texture.GetScale();
        (int from, int to) = (spriteFrame.XLeft, spriteFrame.XRight);

        float yFloor = spriteFrame.Bottom;

        int width = _pixelWidth;

        Span<int> spriteWindowTop = new(scratch.RowsPtr, width);
        Span<int> spriteWindowBottom = new(scratch.OtherRowsPtr, width);

        LayerWindow window = _spriteCache.LayerWindow(depth, _pixelWidth);

        spriteWindowTop[from..(to + 1)].Fill(int.MaxValue);
        spriteWindowBottom[from..(to + 1)].Fill(int.MinValue);

        GameTextureInfo texture = spriteFrame.Texture;
        bool translucent = texture.RenderingOptions.HasFlag(TextureRenderingOptions.Translucent);

        TextureTransform transform = texture.RenderingOptions.IsFlippedX ? TextureTransform.FlippedX : TextureTransform.Normal;

        ref readonly uint floorTextureRef = ref _textures.GetBinaryRef<uint>(texture.Texture, texture.Palette, shade,
            transform);
        uint* screenPtr = (uint*)_buffer;

        PopulateFloorTextureBounds(spriteWindowTop, spriteWindowBottom, in outline);
        _clipper.FloorRows(sprite, depth, out ReadOnlySpan<int> layerTops, out ReadOnlySpan<int> layerBottoms);

        var writer = new SpanWriter(in _texels, scratch.RunsPtr, from, to);

        for (int x = from; x <= to; x++)
        {
            int windowTop = window.Top[x];
            int windowBottom = window.Bottom[x];

            if (windowBottom <= windowTop)
            {
                writer.Skip(x);
                continue;
            }

            int spriteFromY = Math.Max(spriteWindowTop[x], layerTops[x - from]);
            int spriteToY = Math.Min(spriteWindowBottom[x], layerBottoms[x - from]);

            int clampedFromY = Math.Clamp(spriteFromY, windowTop, windowBottom);
            int clampedToY = Math.Clamp(spriteToY, windowTop, windowBottom);

            if (clampedFromY >= clampedToY)
            {
                writer.Skip(x);
                continue;
            }

            Debug.Assert(clampedFromY >= 0);

            writer.Set(x, clampedFromY, clampedToY);
        }

        var mapping = new FloorSpriteMapping(in frame.Eye, yFloor, texture.Width, texture.Height, floorSprite.Angle,
            spriteFrame.PointA, xScale, yScale, spriteFrame.View?.InverseTransform);
        PlaneSpans spans = writer.FinishPlane();

        fixed (uint* texturePtr = &floorTextureRef)
        {
            if (translucent)
            {
                mapping.Draw<DrawAlphaPixel>(in spans, _rowDistances, texturePtr, screenPtr, width);
            }
            else
            {
                mapping.Draw<DrawTransparentPixel>(in spans, _rowDistances, texturePtr, screenPtr, width);
            }
        }
    }

    // per-column top and bottom of the projected, clipped floor polygon
    private static void PopulateFloorTextureBounds(
        scoped Span<int> spriteWindowTop,
        Span<int> spriteWindowBottom,
        in FloorOutline outline)
    {
        int count = outline.PointCount;

        Vector2 previous = outline.ScreenPoints[count - 1];

        for (int i = 0; i < count; i++)
        {
            Vector2 current = outline.ScreenPoints[i];

            (Vector2 left, Vector2 right) = previous.X <= current.X ? (previous, current) : (current, previous);
            previous = current;

            if (left.X == right.X)
            {
                continue;
            }

            int fromX = float.ConvertToIntegerNative<int>(MathF.Ceiling(left.X));
            int toX = float.ConvertToIntegerNative<int>(MathF.Floor(right.X));

            float slope = (right.Y - left.Y) / (right.X - left.X);
            float y = left.Y + (fromX - left.X) * slope;

            for (int x = fromX; x <= toX; x++, y += slope)
            {
                int row = float.ConvertToIntegerNative<int>(y);

                spriteWindowTop[x] = Math.Min(spriteWindowTop[x], row);
                spriteWindowBottom[x] = Math.Max(spriteWindowBottom[x], row);
            }
        }
    }
}
