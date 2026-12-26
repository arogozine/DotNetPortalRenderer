using SoftwareRendererModels.FixedState;
using SoftwareRendererModels.RenderState;
using System.Numerics;
using RenderingEngine.Rendering.Memory;
using RenderingEngine.Rendering.Pixels;
using RenderingEngine.Rendering.Walls;

namespace RenderingEngine.Rendering.Sprites;

// AI Assisted
// draws sprites and transparent walls, and keeps the render window of each portal layer to clip them with
internal sealed unsafe class SpritePass : RenderPass
{
    private Vector<float> _pxV;
    private Vector<float> _pyV;
    private Vector<float> _pSinV;
    private Vector<float> _pCosV;
    private readonly GameRules _rules;

    public SpritePass(FrameResources resources, GameRules rules) : base(resources)
    {
        _rules = rules;
    }

    public void BeginFrame(PlayerFrame player)
    {
        _pxV = Vector.Create(player.X);
        _pyV = Vector.Create(player.Y);
        _pSinV = Vector.Create(player.Sin);
        _pCosV = Vector.Create(player.Cos);

        FillDepthZero();
    }

    private void FillDepthZero()
    {
        Span<int> windowTop = SpriteCacheMemoryPool.GetBucket<int>(SpriteCachePoolBucket.WindowTop)[..PixelWidth];
        Span<int> windowBottom = SpriteCacheMemoryPool.GetBucket<int>(SpriteCachePoolBucket.WindowBottom)[..PixelWidth];

        windowTop.Clear();
        windowBottom.Fill(PixelHeight);
    }

    public void CacheWindowsForSpriteRendering(int depth)
    {
        int offset = depth * PixelWidth;

        ResizeCacheIfNeeded();

        offset += PixelWidth;

        Span<int> windowTop = SpriteCacheMemoryPool.GetBucket<int>(SpriteCachePoolBucket.WindowTop)[offset..];
        Span<int> windowBottom = SpriteCacheMemoryPool.GetBucket<int>(SpriteCachePoolBucket.WindowBottom)[offset..];

        MemoryPool.GetBucket<int>(MemoryPoolBucket.WallStartClamped).CopyTo(windowTop);
        MemoryPool.GetBucket<int>(MemoryPoolBucket.WallEndClamped).CopyTo(windowBottom);

        Clamp(windowTop, windowBottom);

        return;

        void ResizeCacheIfNeeded()
        {
            int minSize = offset + PixelWidth << 1;

            if (SpriteCacheMemoryPool.GetBucketSize<int>() <= minSize)
            {
                SpriteCacheMemoryPool.ReAlloc(minSize);
            }
        }

        void Clamp(Span<int> windowTop, Span<int> windowBottom)
        {
            int* ceilingStartPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.CeilingStart);
            int* floorEndPtr = MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.FloorEnd);

            int start = 0;
            int length = PixelWidth;

            if (Vector.IsHardwareAccelerated && length > 128)
            {
                int rem = length % Vector<int>.Count;
                length -= rem;

                Vector<int> zero = Vector<int>.Zero;
                Vector<int> max = Vector.Create(PixelHeight);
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

                ceilingStart = Math.Clamp(ceilingStart, 0, PixelHeight);
                floorEnd = Math.Clamp(floorEnd, 0, PixelHeight);

                windowTop[i] = Math.Clamp(windowTop[i], ceilingStart, floorEnd);
                windowBottom[i] = Math.Clamp(windowBottom[i], ceilingStart, floorEnd);
            }
        }
    }

    public void DrawTransparentWall(
        ReadOnlySpan<RenderableSector> sectors,
        RenderWindowWallSnapshot renderableWall)
    {
        RenderableWall wall = renderableWall.Wall;
        GameTextureInfo textureInfo = wall.MiddleTexture!;
        ref readonly WallFrame wallFrame = ref Context.WallFrames.For(wall);
        int wallFromX = renderableWall.XLeft;
        int wallToX = renderableWall.XRight;

        ushort* repeatedCountPtr = _rules.CalculateTransparentWall(sectors, renderableWall);

        _ = RepeatedValues.PopulateRepeatedValuesInPlace(repeatedCountPtr, wallToX - wallFromX + 1);

        RenderableSector sector = wall.Sector;

        DrawSpriteShared(sector, renderableWall.Wall.Shade, false, repeatedCountPtr, wallFromX, wallToX, false, textureInfo, _rules.TransparentWallsTile);
    }

    public void DrawSprite(
        ReadOnlySpan<RenderableSector> sectors,
        RenderableSprite sprite,
        RenderWindowSpriteSnapshot layer,
        SpriteClipper clipper)
    {
        switch (sprite)
        {
            case RenderableWallSprite renderableWallSprite:
                DrawWallSprite(sectors, renderableWallSprite, layer, clipper.ColumnLayers(sprite));
                break;
            case RenderableFloorSprite renderableFloorSprite:
                DrawFloorSprite(sectors, renderableFloorSprite, layer, clipper);
                break;
            case RenderableBasicSprite renderableSprite:
                DrawFaceSprite(sectors, renderableSprite, layer, clipper.ColumnLayers(sprite));
                break;
        }
    }

    private unsafe void DrawFaceSprite(ReadOnlySpan<RenderableSector> sectors, RenderableBasicSprite sprite, RenderWindowSpriteSnapshot layer,
        ReadOnlySpan<int> columnLayers)
    {
        ref SpriteFrame frame = ref Context.SpriteFrames.For(sprite);
        uint* textureXLocationPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.TextureXLocation);
        uint* textureYLocationPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.StartingYTexturePosition);
        uint* textureYIncrementPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.TextureYIncrement);
        uint* portalFromClampedPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.PortalFromClamped);
        uint* portalToClampedPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.PortalToClamped);
        ushort* repeatedCountPtr = this.MemoryPool.GetBucketPtr<ushort>(MemoryPoolBucket.Temp);

        int bufferOffset = PixelWidth * layer.Depth;

        Span<int> windowTopSpan = SpriteCacheMemoryPool.GetBucket<int>(SpriteCachePoolBucket.WindowTop)[bufferOffset..];
        Span<int> windowBottomSpan = SpriteCacheMemoryPool.GetBucket<int>(SpriteCachePoolBucket.WindowBottom)[bufferOffset..];

        GameTextureInfo texture = frame.Texture;

        int width = PixelWidth;
        int textureHeight = texture.Height;
        int textureWidth = texture.Width;

        float cameraWidthIncr = 2.0f / width * EngineConstants.CameraPlaneX;

        RenderableSector sector = sectors[sprite.SectorId];

        float rx1 = frame.R1.X;

        int spriteFromX = frame.XLeft;
        int spriteToX = frame.XRight;

        int spriteStartY = frame.YLeftCeil;
        int spriteEndY = frame.YLeftFloor;

        float fromToYDist = frame.Rotated.Y;

        float cameraRay = -1f * EngineConstants.CameraPlaneX + cameraWidthIncr * spriteFromX;

        Debug.Assert(layer.XLeft <= spriteFromX);

        float textureLen = texture.Width / frame.Length;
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

            if (columnLayers[x - spriteFromX] != layer.Depth || floorEnd <= ceilingStart)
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

            portalFromClampedPtr[x] = (uint)clampedFromY;
            portalToClampedPtr[x] = (uint)clampedToY;

            textureXLocationPtr[x] = (uint)textureXLocation;
            textureYLocationPtr[x] = float.ConvertToIntegerNative<uint>(textureYPos);
            textureYIncrementPtr[x] = float.ConvertToIntegerNative<uint>(textureYIncr);
            repeatedCountPtr[x - spriteFromX] = (ushort)length;
        }

        _ = RepeatedValues.PopulateRepeatedValuesInPlace(repeatedCountPtr, length + 1);

        DrawSpriteShared(sector, sprite.Shade, frame.Flipped, repeatedCountPtr, spriteFromX, spriteToX, true, texture);
    }

    private unsafe void DrawWallSprite(ReadOnlySpan<RenderableSector> sectors, RenderableWallSprite sprite, RenderWindowSpriteSnapshot layer,
        ReadOnlySpan<int> columnLayers)
    {
        ref readonly SpriteFrame frame = ref Context.SpriteFrames.For(sprite);
        uint* textureXLocationPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.TextureXLocation);
        uint* textureYLocationPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.StartingYTexturePosition);
        uint* textureYIncrementPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.TextureYIncrement);
        uint* portalFromClampedPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.PortalFromClamped);
        uint* portalToClampedPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.PortalToClamped);
        ushort* repeatedCountPtr = this.MemoryPool.GetBucketPtr<ushort>(MemoryPoolBucket.Temp);

        int bufferOffset = PixelWidth * layer.Depth;

        Span<int> windowTop = SpriteCacheMemoryPool.GetBucket<int>(SpriteCachePoolBucket.WindowTop)[bufferOffset..];
        Span<int> windowBottom = SpriteCacheMemoryPool.GetBucket<int>(SpriteCachePoolBucket.WindowBottom)[bufferOffset..];

        GameTextureInfo texture = frame.Texture;

        int width = PixelWidth;
        int textureHeight = texture.Height;
        int textureWidth = texture.Width;

        RenderableSector sector = sectors[sprite.SectorId];

        int xLeft = frame.XLeft;
        int xRight = frame.XRight;

        int spriteFromX = xLeft;
        int spriteToX = xRight;

        RenderablePlaneInfo yPlaneInfo = WallProjection.CalculateLeftWallYPlaneInfo(in frame, 0);
        float spriteStartY = yPlaneInfo.WallStartY;
        float ceilDistIncr = yPlaneInfo.CeilDistIncr;
        float spriteEndY = yPlaneInfo.WallEndY;
        float floorDistIncr = yPlaneInfo.FloorDistIncr;

        Debug.Assert(layer.XLeft <= spriteFromX);

        int xOffset = 0;

        float xScale = texture.Width / frame.Length;

        (float cameraRay, float cameraWidthIncr, float t1, float d2y, float d2x) = WallProjection.CalculateCameraRay(frame.R1, frame.R2, width, spriteFromX);

        int length = spriteToX - spriteFromX;

        for (int x = spriteFromX; x <= spriteToX; x++, cameraRay += cameraWidthIncr, spriteStartY += ceilDistIncr, spriteEndY += floorDistIncr)
        {
            int ceilingStart = windowTop[x];
            int floorEnd = windowBottom[x];

            if (columnLayers[x - spriteFromX] != layer.Depth || floorEnd <= ceilingStart)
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

            float textureXLocation = WallProjection.CalculateDistance(frame.R1, cameraRay, t1, d2y, d2x);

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

            portalFromClampedPtr[x] = (uint)clampedFromY;
            portalToClampedPtr[x] = (uint)clampedToY;

            textureXLocationPtr[x] = (uint)textureXPos;
            textureYLocationPtr[x] = float.ConvertToIntegerNative<uint>(textureYPos);
            textureYIncrementPtr[x] = float.ConvertToIntegerNative<uint>(textureYIncr);
            repeatedCountPtr[x - spriteFromX] = (ushort)length;
        }

        _ = RepeatedValues.PopulateRepeatedValuesInPlace(repeatedCountPtr, length + 1);

        DrawSpriteShared(sector, sprite.Shade, frame.Flipped, repeatedCountPtr, spriteFromX, spriteToX, false, texture);
    }

    private void DrawSpriteShared(
        RenderableSector sector,
        short? shade,
        bool flipped,
        ushort* repeatedCountPtr,
        int spriteFromX, int spriteToX,
        bool renderHorizontally,
        GameTextureInfo texture,
        bool tiled = false
        )
    {
        uint* textureXLocationPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.TextureXLocation);
        uint* textureYLocationPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.StartingYTexturePosition);
        uint* textureYIncrementPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.TextureYIncrement);
        uint* portalFromClampedPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.PortalFromClamped);
        uint* portalToClampedPtr = this.MemoryPool.GetBucketPtr<uint>(MemoryPoolBucket.PortalToClamped);
        
        int textureHeight = texture.Height;

        uint* screenPtr = (uint*)Buffer;
        uint width = (uint)PixelWidth;

        bool isPowerOfTwo = SharedHelpers.IsPowerOfTwo(textureHeight);
        float alpha = Math.Clamp(texture.Alpha, 0f, 1f);

        fixed (uint* texturePtr = &GetTextureRef())
        {
            if (renderHorizontally)
            {
                if (alpha == 1f)
                {
                    ICoreRenderer<DrawTransparentPixel>.RenderSpriteHorizontally(spriteFromX, spriteToX, width, repeatedCountPtr, texturePtr, screenPtr, portalFromClampedPtr, portalToClampedPtr, textureXLocationPtr, textureYLocationPtr, textureYIncrementPtr);
                }
                else
                {
                    ICoreRenderer<DrawAlphaPixel>.RenderSpriteHorizontally(spriteFromX, spriteToX, width, repeatedCountPtr, texturePtr, screenPtr, portalFromClampedPtr, portalToClampedPtr, textureXLocationPtr, textureYLocationPtr, textureYIncrementPtr);
                }
            }
            else
            {
                if (alpha == 1f)
                {
                    if (isPowerOfTwo)
                    {
                        CoreRendererForPowTextures<DrawTransparentPixel>.RenderWall(spriteFromX, spriteToX, width, textureHeight, repeatedCountPtr, texturePtr, screenPtr, portalFromClampedPtr, portalToClampedPtr, textureXLocationPtr, textureYLocationPtr, textureYIncrementPtr);
                    }
                    else if (tiled)
                    {
                        CoreRendererForOddTextures<DrawTransparentPixel>.RenderWall(spriteFromX, spriteToX, width, textureHeight, repeatedCountPtr, texturePtr, screenPtr, portalFromClampedPtr, portalToClampedPtr, textureXLocationPtr, textureYLocationPtr, textureYIncrementPtr);
                    }
                    else
                    {
                        CoreRendererForUntiledTextures<DrawTransparentPixel>.RenderWall(spriteFromX, spriteToX, width, textureHeight, repeatedCountPtr, texturePtr, screenPtr, portalFromClampedPtr, portalToClampedPtr, textureXLocationPtr, textureYLocationPtr, textureYIncrementPtr);
                    }
                }
                else
                {
                    if (isPowerOfTwo)
                    {
                        CoreRendererForPowTextures<DrawAlphaPixel>.RenderWall(spriteFromX, spriteToX, width, textureHeight, repeatedCountPtr, texturePtr, screenPtr, portalFromClampedPtr, portalToClampedPtr, textureXLocationPtr, textureYLocationPtr, textureYIncrementPtr);
                    }
                    else if (tiled)
                    {
                        CoreRendererForOddTextures<DrawAlphaPixel>.RenderWall(spriteFromX, spriteToX, width, textureHeight, repeatedCountPtr, texturePtr, screenPtr, portalFromClampedPtr, portalToClampedPtr, textureXLocationPtr, textureYLocationPtr, textureYIncrementPtr);
                    }
                    else
                    {
                        CoreRendererForUntiledTextures<DrawAlphaPixel>.RenderWall(spriteFromX, spriteToX, width, textureHeight, repeatedCountPtr, texturePtr, screenPtr, portalFromClampedPtr, portalToClampedPtr, textureXLocationPtr, textureYLocationPtr, textureYIncrementPtr);
                    }
                }
            }
        }

        return;

        ref uint GetTextureRef()
        {
            bool flipY = texture.RenderingOptions.IsFlippedY;
            bool flipX = texture.RenderingOptions.IsFlippedX;

            var transform = TextureTransform.Rotated;

            if (flipY)
            {
                transform |= TextureTransform.FlippedY;
            }

            if (flipX)
            {
                transform |= TextureTransform.FlippedX;
            }

            if (flipped)
            {
                transform ^= TextureTransform.FlippedX;
            }

            return ref Textures.GetBinaryRef<uint>(texture.Texture, texture.Palette, shade ?? sector.FloorShade,
                transform);
        }
    }

    private void DrawFloorSprite(
        ReadOnlySpan<RenderableSector> sectors,
        RenderableFloorSprite sprite,
        RenderWindowSpriteSnapshot layer,
        SpriteClipper clipper)
    {
        ref SpriteFrame frame = ref Context.SpriteFrames.For(sprite);
        ref FloorOutline outline = ref Context.SpriteFrames.Outline(sprite);
        RenderableSector sector = sectors[sprite.SectorId];

        (float xScale, float yScale) = frame.Texture.GetScale();
        (int from, int to) = (frame.XLeft, frame.XRight);

        float yFloor = frame.Bottom;

        int width = PixelWidth;

        // these buckets are free here: a floor sprite has no texture columns to prepare
        Span<int> spriteWindowTop = MemoryPool.GetBucket<int>(MemoryPoolBucket.TextureXLocation)[..width];
        Span<int> spriteWindowBottom = MemoryPool.GetBucket<int>(MemoryPoolBucket.TextureYIncrement)[..width];

        int bufferOffset = PixelWidth * layer.Depth;

        Span<int> windowTopSpan = SpriteCacheMemoryPool.GetBucket<int>(SpriteCachePoolBucket.WindowTop)[bufferOffset..];
        Span<int> windowBottomSpan = SpriteCacheMemoryPool.GetBucket<int>(SpriteCachePoolBucket.WindowBottom)[bufferOffset..];

        spriteWindowTop[from..(to + 1)].Fill(int.MaxValue);
        spriteWindowBottom[from..(to + 1)].Fill(int.MinValue);

        GameTextureInfo texture = frame.Texture;
        bool translucent = texture.RenderingOptions.HasFlag(TextureRenderingOptions.Translucent);

        TextureTransform transform = texture.RenderingOptions.IsFlippedX ? TextureTransform.FlippedX : TextureTransform.Normal;

        ref uint floorTextureRef = ref Textures.GetBinaryRef<uint>(texture.Texture, texture.Palette, sprite.Shade ?? sector.FloorShade,
            transform);
        uint* screenPtr = (uint*)Buffer;

        (float sin, float cos) = MathF.SinCos(sprite.Angle);
        Vector<float> spriteSinV = Vector.Create(sin);
        Vector<float> spriteCosV = Vector.Create(cos);

        // the corner of the tile's first texel
        Vector<float> originXV = Vector.Create(frame.PointA.X);
        Vector<float> originYV = Vector.Create(frame.PointA.Y);

        PopulateFloorTextureBounds(spriteWindowTop, spriteWindowBottom, in outline);
        clipper.FloorRows(sprite, layer.Depth, out ReadOnlySpan<int> layerTops, out ReadOnlySpan<int> layerBottoms);

        Vector<float> xScaleV = Vector.Create(1f / xScale);
        Vector<float> yScaleV = Vector.Create(1f / yScale);

        int length = to - from + 1;
        int* portalFromClampedPtr = this.MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.PortalFromClamped);
        int* portalToClampedPtr = this.MemoryPool.GetBucketPtr<int>(MemoryPoolBucket.PortalToClamped);
        ushort* repeatedCountPtr = this.MemoryPool.GetBucketPtr<ushort>(MemoryPoolBucket.Temp);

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

            portalFromClampedPtr[x] = clampedFromY;
            portalToClampedPtr[x] = clampedToY;
            repeatedCountPtr[x - from] = (ushort)length;

            Debug.Assert(length > x - from);
            Debug.Assert(clampedFromY >= 0);
        }

        _ = RepeatedValues.PopulateRepeatedValuesInPlace(repeatedCountPtr, length);

        fixed (uint* texturePtr = &floorTextureRef)
        {
            if (translucent)
            {
                ICoreRenderer<DrawAlphaPixel>.RenderFloorOrCeilingSprite(RowDistances, repeatedCountPtr, screenPtr, texturePtr, from, to,
                    portalFromClampedPtr, portalToClampedPtr,
                    width,
                    yFloor, texture.Width, texture.Height, spriteSinV, spriteCosV, originXV, originYV, xScaleV, yScaleV,
                    _pSinV, _pCosV, _pxV, _pyV);
            }
            else
            {
                ICoreRenderer<DrawTransparentPixel>.RenderFloorOrCeilingSprite(RowDistances, repeatedCountPtr, screenPtr, texturePtr, from, to,
                    portalFromClampedPtr, portalToClampedPtr,
                    width,
                    yFloor, texture.Width, texture.Height, spriteSinV, spriteCosV, originXV, originYV, xScaleV, yScaleV,
                    _pSinV, _pCosV, _pxV, _pyV);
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
