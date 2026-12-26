using RenderingEngine.Rendering.Textures;
using Tooling;
using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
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

    // the first layer is not clipped
    public void BeginFrame()
    {
        Span<int> windowTop = _spriteCache.GetBucket<int>(SpriteCachePoolBucket.WindowTop)[.._pixelWidth];
        Span<int> windowBottom = _spriteCache.GetBucket<int>(SpriteCachePoolBucket.WindowBottom)[.._pixelWidth];

        windowTop.Clear();
        windowBottom.Fill(_pixelHeight);
    }

    public void CacheWindowsForSpriteRendering(int depth)
    {
        int offset = depth * _pixelWidth;

        ResizeCacheIfNeeded();

        offset += _pixelWidth;

        Span<int> windowTop = _spriteCache.GetBucket<int>(SpriteCachePoolBucket.WindowTop)[offset..];
        Span<int> windowBottom = _spriteCache.GetBucket<int>(SpriteCachePoolBucket.WindowBottom)[offset..];

        _rows.Top.CopyTo(windowTop);
        _rows.Bottom.CopyTo(windowBottom);

        Clamp(windowTop, windowBottom);

        return;

        void ResizeCacheIfNeeded()
        {
            int minSize = offset + _pixelWidth << 1;

            if (_spriteCache.GetBucketSize<int>() <= minSize)
            {
                _spriteCache.ReAlloc(minSize);
            }
        }

        void Clamp(Span<int> windowTop, Span<int> windowBottom)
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
        RenderableWall wall = renderableWall.Wall;
        GameTextureInfo textureInfo = wall.MiddleTexture!;

        TexturedSpans spans = _rules.CalculateTransparentWall(in frame, renderableWall, scratch.RunsPtr);

        _ = RepeatedValues.PopulateRepeatedValuesInPlace(spans.RunsPtr, spans.ToX - spans.FromX + 1);

        RenderableSector sector = wall.Sector;

        DrawSpriteShared(sector, renderableWall.Wall.Shade, false, in spans, false, textureInfo, _rules.TransparentWallsTile);
    }

    public void DrawSprite(
        in FrameContext frame,
        RenderableSprite sprite,
        int depth,
        ColumnScratch scratch)
    {
        switch (sprite)
        {
            case RenderableWallSprite renderableWallSprite:
                DrawWallSprite(in frame, renderableWallSprite, depth, _clipper.ColumnLayers(sprite), scratch);
                break;
            case RenderableFloorSprite renderableFloorSprite:
                DrawFloorSprite(in frame, renderableFloorSprite, depth, scratch);
                break;
            case RenderableBasicSprite renderableSprite:
                DrawFaceSprite(in frame, renderableSprite, depth, _clipper.ColumnLayers(sprite), scratch);
                break;
        }
    }

    private unsafe void DrawFaceSprite(in FrameContext frame, RenderableBasicSprite sprite, int depth,
        ReadOnlySpan<int> columnLayers, ColumnScratch scratch)
    {
        ref SpriteFrame spriteFrame = ref _spriteFrames.For(sprite);
        uint* texelXPtr = (uint*)_texels.TexelXPtr;
        uint* texelYPtr = (uint*)_texels.TexelYPtr;
        uint* texelYStepPtr = (uint*)_texels.TexelYStepPtr;
        uint* spanTopPtr = (uint*)_texels.SpanTopPtr;
        uint* spanBottomPtr = (uint*)_texels.SpanBottomPtr;
        ushort* repeatedCountPtr = scratch.RunsPtr;

        int bufferOffset = _pixelWidth * depth;

        Span<int> windowTopSpan = _spriteCache.GetBucket<int>(SpriteCachePoolBucket.WindowTop)[bufferOffset..];
        Span<int> windowBottomSpan = _spriteCache.GetBucket<int>(SpriteCachePoolBucket.WindowBottom)[bufferOffset..];

        GameTextureInfo texture = spriteFrame.Texture;

        int width = _pixelWidth;
        int textureHeight = texture.Height;
        int textureWidth = texture.Width;

        float cameraWidthIncr = 2.0f / width * EngineConstants.CameraPlaneX;

        RenderableSector sector = frame.Sectors[sprite.SectorId];

        float rx1 = spriteFrame.R1.X;

        int spriteFromX = spriteFrame.XLeft;
        int spriteToX = spriteFrame.XRight;

        int spriteStartY = spriteFrame.YLeftCeil;
        int spriteEndY = spriteFrame.YLeftFloor;

        float fromToYDist = spriteFrame.Rotated.Y;

        float cameraRay = -1f * EngineConstants.CameraPlaneX + cameraWidthIncr * spriteFromX;

        float textureLen = texture.Width / spriteFrame.Length;
        int length = spriteToX - spriteFromX;

        int spriteStartRow = float.ConvertToIntegerNative<int>(spriteStartY);
        int spriteEndRow = float.ConvertToIntegerNative<int>(spriteEndY);
        int spriteHeight = spriteEndRow - spriteStartRow;
        // a sprite without rows never uses its texture step, as every clamped column range is empty
        int textureYIncr = spriteHeight > 0 ? (textureHeight << 16) / spriteHeight : 0;

        for (int x = spriteFromX; x <= spriteToX; x++, cameraRay += cameraWidthIncr)
        {
            int ceilingStart = windowTopSpan[x];
            int floorEnd = windowBottomSpan[x];

            if (columnLayers[x - spriteFromX] != depth || floorEnd <= ceilingStart)
            {
                repeatedCountPtr[x - spriteFromX] = 0;
                continue;
            }

            int clampedFromY = Math.Clamp(spriteStartRow, ceilingStart, floorEnd);
            int clampedToY = Math.Clamp(spriteEndRow, ceilingStart, floorEnd);

            if (clampedFromY >= clampedToY)
            {
                repeatedCountPtr[x - spriteFromX] = 0;
                continue;
            }

            float distX = MathF.FusedMultiplyAdd(fromToYDist, cameraRay, -rx1);
            int textureXLocation = float.ConvertToIntegerNative<int>(MathF.Abs(distX) * textureLen);

            if (textureXLocation >= textureWidth)
            {
                repeatedCountPtr[x - spriteFromX] = 0;
                continue;
            }

            textureXLocation *= textureHeight;

            int textureYPos = (clampedFromY - spriteStartRow) * textureYIncr;

            spanTopPtr[x] = (uint)clampedFromY;
            spanBottomPtr[x] = (uint)clampedToY;

            texelXPtr[x] = (uint)textureXLocation;
            texelYPtr[x] = float.ConvertToIntegerNative<uint>(textureYPos);
            texelYStepPtr[x] = float.ConvertToIntegerNative<uint>(textureYIncr);
            repeatedCountPtr[x - spriteFromX] = (ushort)length;
        }

        _ = RepeatedValues.PopulateRepeatedValuesInPlace(repeatedCountPtr, length + 1);

        TexturedSpans spans = _texels.Spans(_texels.SpanTopPtr, _texels.SpanBottomPtr, repeatedCountPtr, spriteFromX, spriteToX);

        DrawSpriteShared(sector, sprite.Shade, spriteFrame.Flipped, in spans, true, texture);
    }

    private unsafe void DrawWallSprite(in FrameContext frame, RenderableWallSprite sprite, int depth,
        ReadOnlySpan<int> columnLayers, ColumnScratch scratch)
    {
        ref readonly SpriteFrame spriteFrame = ref _spriteFrames.For(sprite);
        uint* texelXPtr = (uint*)_texels.TexelXPtr;
        uint* texelYPtr = (uint*)_texels.TexelYPtr;
        uint* texelYStepPtr = (uint*)_texels.TexelYStepPtr;
        uint* spanTopPtr = (uint*)_texels.SpanTopPtr;
        uint* spanBottomPtr = (uint*)_texels.SpanBottomPtr;
        ushort* repeatedCountPtr = scratch.RunsPtr;

        int bufferOffset = _pixelWidth * depth;

        Span<int> windowTop = _spriteCache.GetBucket<int>(SpriteCachePoolBucket.WindowTop)[bufferOffset..];
        Span<int> windowBottom = _spriteCache.GetBucket<int>(SpriteCachePoolBucket.WindowBottom)[bufferOffset..];

        GameTextureInfo texture = spriteFrame.Texture;

        int width = _pixelWidth;
        int textureHeight = texture.Height;
        int textureWidth = texture.Width;

        RenderableSector sector = frame.Sectors[sprite.SectorId];

        int xLeft = spriteFrame.XLeft;
        int xRight = spriteFrame.XRight;

        int spriteFromX = xLeft;
        int spriteToX = xRight;

        RenderablePlaneInfo yPlaneInfo = WallProjection.CalculateLeftWallYPlaneInfo(in spriteFrame, 0);
        float spriteStartY = yPlaneInfo.WallStartY;
        float ceilDistIncr = yPlaneInfo.CeilDistIncr;
        float spriteEndY = yPlaneInfo.WallEndY;
        float floorDistIncr = yPlaneInfo.FloorDistIncr;

        int xOffset = 0;

        float xScale = texture.Width / spriteFrame.Length;

        (float cameraRay, float cameraWidthIncr, float t1, float d2y, float d2x) = WallProjection.CalculateCameraRay(spriteFrame.R1, spriteFrame.R2, width, spriteFromX);

        int length = spriteToX - spriteFromX;

        for (int x = spriteFromX; x <= spriteToX; x++, cameraRay += cameraWidthIncr, spriteStartY += ceilDistIncr, spriteEndY += floorDistIncr)
        {
            int ceilingStart = windowTop[x];
            int floorEnd = windowBottom[x];

            if (columnLayers[x - spriteFromX] != depth || floorEnd <= ceilingStart)
            {
                repeatedCountPtr[x - spriteFromX] = 0;
                continue;
            }

            int spriteStartRow = float.ConvertToIntegerNative<int>(spriteStartY);
            int spriteEndRow = float.ConvertToIntegerNative<int>(spriteEndY);
            int clampedFromY = Math.Clamp(spriteStartRow, ceilingStart, floorEnd);
            int clampedToY = Math.Clamp(spriteEndRow, ceilingStart, floorEnd);

            if (clampedFromY >= clampedToY)
            {
                repeatedCountPtr[x - spriteFromX] = 0;
                continue;
            }

            float textureXLocation = WallProjection.CalculateDistance(spriteFrame.R1, cameraRay, t1, d2y, d2x);

            textureXLocation = MathF.FusedMultiplyAdd(textureXLocation, xScale, xOffset);

            if (textureXLocation >= textureWidth)
            {
                repeatedCountPtr[x - spriteFromX] = 0;
                continue;
            }

            int textureYIncr = (textureHeight << 16) / (spriteEndRow - spriteStartRow);
            int textureXPos = float.ConvertToIntegerNative<int>(textureXLocation);
            textureXPos *= textureHeight;

            int textureYPos = (clampedFromY - spriteStartRow) * textureYIncr;

            spanTopPtr[x] = (uint)clampedFromY;
            spanBottomPtr[x] = (uint)clampedToY;

            texelXPtr[x] = (uint)textureXPos;
            texelYPtr[x] = float.ConvertToIntegerNative<uint>(textureYPos);
            texelYStepPtr[x] = float.ConvertToIntegerNative<uint>(textureYIncr);
            repeatedCountPtr[x - spriteFromX] = (ushort)length;
        }

        _ = RepeatedValues.PopulateRepeatedValuesInPlace(repeatedCountPtr, length + 1);

        TexturedSpans spans = _texels.Spans(_texels.SpanTopPtr, _texels.SpanBottomPtr, repeatedCountPtr, spriteFromX, spriteToX);

        DrawSpriteShared(sector, sprite.Shade, spriteFrame.Flipped, in spans, false, texture);
    }

    private void DrawSpriteShared(
        RenderableSector sector,
        short? shade,
        bool flipped,
        in TexturedSpans spans,
        bool renderHorizontally,
        GameTextureInfo texture,
        bool tiled = false
        )
    {
        uint* screenPtr = (uint*)_buffer;
        bool opaque = Math.Clamp(texture.Alpha, 0f, 1f) == 1f;

        ref uint textureRef = ref _textures.GetBinaryRef<uint>(texture.Texture, texture.Palette, shade ?? sector.FloorShade,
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
        RenderableFloorSprite sprite,
        int depth,
        ColumnScratch scratch)
    {
        ref SpriteFrame spriteFrame = ref _spriteFrames.For(sprite);
        ref FloorOutline outline = ref _spriteFrames.Outline(sprite);
        RenderableSector sector = frame.Sectors[sprite.SectorId];

        (float xScale, float yScale) = spriteFrame.Texture.GetScale();
        (int from, int to) = (spriteFrame.XLeft, spriteFrame.XRight);

        float yFloor = spriteFrame.Bottom;

        int width = _pixelWidth;

        Span<int> spriteWindowTop = new(scratch.RowsPtr, width);
        Span<int> spriteWindowBottom = new(scratch.OtherRowsPtr, width);

        int bufferOffset = _pixelWidth * depth;

        Span<int> windowTopSpan = _spriteCache.GetBucket<int>(SpriteCachePoolBucket.WindowTop)[bufferOffset..];
        Span<int> windowBottomSpan = _spriteCache.GetBucket<int>(SpriteCachePoolBucket.WindowBottom)[bufferOffset..];

        spriteWindowTop[from..(to + 1)].Fill(int.MaxValue);
        spriteWindowBottom[from..(to + 1)].Fill(int.MinValue);

        GameTextureInfo texture = spriteFrame.Texture;
        bool translucent = texture.RenderingOptions.HasFlag(TextureRenderingOptions.Translucent);

        TextureTransform transform = texture.RenderingOptions.IsFlippedX ? TextureTransform.FlippedX : TextureTransform.Normal;

        ref uint floorTextureRef = ref _textures.GetBinaryRef<uint>(texture.Texture, texture.Palette, sprite.Shade ?? sector.FloorShade,
            transform);
        uint* screenPtr = (uint*)_buffer;
        ref readonly EyeVectors eyeV = ref frame.EyeV;

        (float sin, float cos) = MathF.SinCos(sprite.Angle);
        Vector<float> spriteSinV = Vector.Create(sin);
        Vector<float> spriteCosV = Vector.Create(cos);

        // the corner of the tile's first texel
        Vector<float> originXV = Vector.Create(spriteFrame.PointA.X);
        Vector<float> originYV = Vector.Create(spriteFrame.PointA.Y);

        PopulateFloorTextureBounds(spriteWindowTop, spriteWindowBottom, in outline);
        _clipper.FloorRows(sprite, depth, out ReadOnlySpan<int> layerTops, out ReadOnlySpan<int> layerBottoms);

        Vector<float> xScaleV = Vector.Create(1f / xScale);
        Vector<float> yScaleV = Vector.Create(1f / yScale);

        int length = to - from + 1;
        int* spanTopPtr = _texels.SpanTopPtr;
        int* spanBottomPtr = _texels.SpanBottomPtr;
        ushort* repeatedCountPtr = scratch.RunsPtr;

        for (int x = from; x <= to; x++)
        {
            int windowTop = windowTopSpan[x];
            int windowBottom = windowBottomSpan[x];

            if (windowBottom <= windowTop)
            {
                repeatedCountPtr[x - from] = 0;
                continue;
            }

            int spriteFromY = Math.Max(spriteWindowTop[x], layerTops[x - from]);
            int spriteToY = Math.Min(spriteWindowBottom[x], layerBottoms[x - from]);

            int clampedFromY = Math.Clamp(spriteFromY, windowTop, windowBottom);
            int clampedToY = Math.Clamp(spriteToY, windowTop, windowBottom);

            if (clampedFromY >= clampedToY)
            {
                repeatedCountPtr[x - from] = 0;
                continue;
            }

            spanTopPtr[x] = clampedFromY;
            spanBottomPtr[x] = clampedToY;
            repeatedCountPtr[x - from] = (ushort)length;

            Debug.Assert(length > x - from);
            Debug.Assert(clampedFromY >= 0);
        }

        _ = RepeatedValues.PopulateRepeatedValuesInPlace(repeatedCountPtr, length);

        fixed (uint* texturePtr = &floorTextureRef)
        {
            if (translucent)
            {
                ICoreRenderer<DrawAlphaPixel>.RenderFloorOrCeilingSprite(_rowDistances, repeatedCountPtr, screenPtr, texturePtr, from, to,
                    spanTopPtr, spanBottomPtr,
                    width,
                    yFloor, texture.Width, texture.Height, spriteSinV, spriteCosV, originXV, originYV, xScaleV, yScaleV,
                    eyeV.Sin, eyeV.Cos, eyeV.X, eyeV.Y);
            }
            else
            {
                ICoreRenderer<DrawTransparentPixel>.RenderFloorOrCeilingSprite(_rowDistances, repeatedCountPtr, screenPtr, texturePtr, from, to,
                    spanTopPtr, spanBottomPtr,
                    width,
                    yFloor, texture.Width, texture.Height, spriteSinV, spriteCosV, originXV, originYV, xScaleV, yScaleV,
                    eyeV.Sin, eyeV.Cos, eyeV.X, eyeV.Y);
            }
        }
    }

    // per-column top and bottom of the projected, clipped floor polygon
    private static void PopulateFloorTextureBounds(
        Span<int> spriteWindowTop,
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
